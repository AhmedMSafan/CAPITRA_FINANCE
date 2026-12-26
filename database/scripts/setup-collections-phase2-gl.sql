-- =====================================================================================================================
-- Capitra: GL of Collections Phase 2, settlements and legal fees (Ahmed, 17 Dec 2026).
-- Run in pgAdmin > Query Tool on CAPITRA_DB after the app has started once. Press F5. Safe to run again: what exists is kept.
-- Needs: setup-collection-gl.sql and setup-returned-cheque-charge.sql (product COLLECTION, account 230104, account 510102),
--        the Consumer Finance product CONSUMER_GOODS_FINANCE with its rule LND_WRITE_OFF (setup-lending-gl.sql and its rules).
--
-- Part 1: accounts, each copied from a sibling (same parent and type):
--   510104 Legal Expenses          (from 510102 Facility Charges)
--   510105 Settlement Discounts    (from 510102 Facility Charges)
--   230105 Legal Fees Payable      (from 230104 Customer Unallocated Receipts)
-- Part 2: journal category COL_LEGAL and two rules of product COLLECTION (source COLLECTION), each linked to its action:
--   COL_LEGAL_FEE          "Legal fee"          amount FEE_AMOUNT       DR 510104 Legal Expenses / CR 230105 Legal Fees Payable
--   COL_LEGAL_FEE_PAYMENT  "Legal fee payment"  amount PAYMENT_AMOUNT   DR 230104 Customer Unallocated Receipts / CR 510104 Legal Expenses
-- Part 3: journal category LND_SETTLEMENT and rule LND_SETTLEMENT_WAIVER "Consumer Finance Settlement waiver" of product CONSUMER_GOODS_FINANCE
--   (source CONSUMER_FINANCE): the lines of its LND_WRITE_OFF copied, each amount code ..._WRITTEN_OFF becoming ..._WAIVED, and the debit of
--   PRINCIPAL_WAIVED, INTEREST_WAIVED, LATE_FEE_WAIVED and CHARGES_WAIVED going to 510105 Settlement Discounts (the suspense and insurance
--   lines are kept as they are). Without LND_WRITE_OFF the rule is made without lines.
-- Part 4 (fix, 17 Dec 2026): each of PRINCIPAL_WAIVED, INTEREST_WAIVED, LATE_FEE_WAIVED, CHARGES_WAIVED and INSURANCE_WAIVED still without
--   lines gets two: DR 510105 Settlement Discounts / CR the account the product's LND_RECEIPT credits for that part when it is paid
--   (..._PAID). Run the script again to add them; lines already there are kept. The suspense lines (INTEREST_SUSPENSE_WAIVED,
--   LATE_FEE_SUSPENSE_WAIVED) are only needed for finances in non-accrual: add them on the screen if a notice says they are missing.
-- =====================================================================================================================

CREATE OR REPLACE FUNCTION pg_temp.cap_account(p_from text, p_code text, p_en text, p_ar text, p_descr text, p_sort int) RETURNS bigint
LANGUAGE plpgsql AS $f$
DECLARE
  t  "GL_ACCOUNTS"%ROWTYPE;
  tv "GL_COA_SEGMENT_VALUES"%ROWTYPE;
  v_sv bigint;
  v_id bigint;
BEGIN
  SELECT * INTO t FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = p_from ORDER BY "ACCOUNT_ID" LIMIT 1;
  IF t."ACCOUNT_ID" IS NULL THEN
    RAISE EXCEPTION 'GL account % was not found. Nothing changed.', p_from;
  END IF;
  IF EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = p_code AND "ACCOUNT_NAME_EN" <> p_en) THEN
    RAISE EXCEPTION 'GL account % already exists with another name. Nothing changed.', p_code;
  END IF;
  SELECT * INTO tv FROM "GL_COA_SEGMENT_VALUES" WHERE "SEGMENT_VALUE_ID" = t."ACCOUNT_SEGMENT_VALUE_ID";

  INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID",
                                       "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT tv."COA_SEGMENT_ID", p_code, p_en, p_ar, NULL, tv."PARENT_VALUE_ID", false, true, true, tv."EFFECTIVE_START_DATE", p_sort, 'SETUP', now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = p_code);
  SELECT "SEGMENT_VALUE_ID" INTO v_sv FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = p_code;

  INSERT INTO "GL_ACCOUNTS" ("COA_ID", "ACCOUNT_CODE", "ACCOUNT_NAME_EN", "ACCOUNT_NAME_AR", "DESCRIPTION", "PARENT_ACCOUNT_ID",
                             "ACCOUNT_SEGMENT_VALUE_ID", "ACCOUNT_TYPE", "NORMAL_BALANCE", "FINANCIAL_STATEMENT_CLASS", "CASH_FLOW_CLASS",
                             "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_CONTROL_ACCOUNT", "IS_RECONCILIATION", "IS_BRANCH_REQUIRED",
                             "IS_COST_CENTER_REQUIRED", "IS_BUSINESS_LINE_REQUIRED", "IS_MANUAL_JOURNAL_ALLOWED", "IS_SUBLEDGER_POSTING_ALLOWED",
                             "IS_CURRENCY_REVALUATION", "IS_RETAINED_EARNINGS", "IS_ACTIVE", "EFFECTIVE_START_DATE", "SORT_ORDER",
                             "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT t."COA_ID", p_code, p_en, p_ar, p_descr, t."PARENT_ACCOUNT_ID",
         v_sv, t."ACCOUNT_TYPE", t."NORMAL_BALANCE", t."FINANCIAL_STATEMENT_CLASS", t."CASH_FLOW_CLASS",
         false, true, t."IS_CONTROL_ACCOUNT", t."IS_RECONCILIATION", t."IS_BRANCH_REQUIRED",
         t."IS_COST_CENTER_REQUIRED", t."IS_BUSINESS_LINE_REQUIRED", t."IS_MANUAL_JOURNAL_ALLOWED", t."IS_SUBLEDGER_POSTING_ALLOWED",
         t."IS_CURRENCY_REVALUATION", false, true, t."EFFECTIVE_START_DATE", p_sort, 'SETUP', now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = p_code);
  SELECT "ACCOUNT_ID" INTO v_id FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = p_code;
  RETURN v_id;
END $f$;

DO $$
DECLARE
  v_by       text := 'SETUP';
  v_from     date := DATE '2020-01-01';
  v_legal    bigint;
  v_discount bigint;
  v_payable  bigint;
  v_receipts bigint;
  v_source   bigint;
  v_cat      bigint;
  v_product  bigint;
  v_rule     bigint;
  v_wo       bigint;
  v_lines    int;
  v_part     text;
  v_line     "ADM_PRODUCT_EVENT_RULE_GL_LINES"%ROWTYPE;
BEGIN
  -- Part 1 -------------------------------------------------------------------------------------------------------------
  v_legal    := pg_temp.cap_account('510102', '510104', 'Legal Expenses', 'مصروفات قضائية', 'Court and lawyer fees of legal cases', 104);
  v_discount := pg_temp.cap_account('510102', '510105', 'Settlement Discounts', 'خصومات التسويات', 'What settlements of overdue finances waive', 105);
  v_payable  := pg_temp.cap_account('230104', '230105', 'Legal Fees Payable', 'مصروفات قضائية مستحقة', 'Court and lawyer fees to be paid', 105);
  SELECT "ACCOUNT_ID" INTO v_receipts FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '230104' ORDER BY "ACCOUNT_ID" LIMIT 1;

  -- Part 2 -------------------------------------------------------------------------------------------------------------
  SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'COLLECTION';
  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'COLLECTION';
  IF v_product IS NULL OR v_source IS NULL THEN
    RAISE EXCEPTION 'Product COLLECTION or journal source COLLECTION is missing. Run setup-returned-cheque-charge.sql first. Nothing changed.';
  END IF;

  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT 'COL_LEGAL', 'Legal Fees', 'المصروفات القضائية', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
         'Court and lawyer fees of legal cases, and their payment back by the customer.', v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_LEGAL');
  SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_LEGAL';

  -- the fee
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'COL_LEGAL_FEE';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule COL_LEGAL_FEE exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'COL_LEGAL_FEE', 'Legal fee', 'أتعاب ومصروفات قضائية', 5, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, 10, 'D', 'FEE_AMOUNT', 'ACCOUNT', v_legal, 'Legal fee of a legal case', true, v_by, now(), 1),
           (v_rule, NULL, 1, 20, 'C', 'FEE_AMOUNT', 'ACCOUNT', v_payable, 'Due to the court or the lawyer', true, v_by, now(), 1);
    RAISE NOTICE 'rule COL_LEGAL_FEE created (id %)', v_rule;
  END IF;
  INSERT INTO "ADM_PRODUCT_ACTIONS" ("PRODUCT_ID", "ACTION_CODE", "PRODUCT_EVENT_RULE_ID", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  VALUES (v_product, 'COL_LEGAL_FEE', v_rule, true, v_by, now(), 1)
  ON CONFLICT ("ACTION_CODE") DO NOTHING;

  -- its payment back by the customer
  v_rule := NULL;
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'COL_LEGAL_FEE_PAYMENT';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule COL_LEGAL_FEE_PAYMENT exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'COL_LEGAL_FEE_PAYMENT', 'Legal fee payment', 'سداد المصروفات القضائية', 6, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, 10, 'D', 'PAYMENT_AMOUNT', 'ACCOUNT', v_receipts, 'Paid from the customer''s receipts', true, v_by, now(), 1),
           (v_rule, NULL, 1, 20, 'C', 'PAYMENT_AMOUNT', 'ACCOUNT', v_legal, 'Legal fee recovered from the customer', true, v_by, now(), 1);
    RAISE NOTICE 'rule COL_LEGAL_FEE_PAYMENT created (id %)', v_rule;
  END IF;
  INSERT INTO "ADM_PRODUCT_ACTIONS" ("PRODUCT_ID", "ACTION_CODE", "PRODUCT_EVENT_RULE_ID", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  VALUES (v_product, 'COL_LEGAL_FEE_PAYMENT', v_rule, true, v_by, now(), 1)
  ON CONFLICT ("ACTION_CODE") DO NOTHING;

  -- Part 3 -------------------------------------------------------------------------------------------------------------
  v_product := NULL; v_source := NULL; v_cat := NULL; v_rule := NULL;
  SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'CONSUMER_GOODS_FINANCE';
  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CONSUMER_FINANCE';
  IF v_product IS NULL OR v_source IS NULL THEN
    RAISE EXCEPTION 'Product CONSUMER_GOODS_FINANCE or journal source CONSUMER_FINANCE is missing. Run setup-lending-gl.sql first.';
  END IF;

  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT 'LND_SETTLEMENT', 'Consumer Finance Settlement', 'تسويات التمويل الاستهلاكي', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
         'What a Collections settlement of an overdue finance waives when it is paid.', v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'LND_SETTLEMENT');
  SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'LND_SETTLEMENT';

  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'LND_SETTLEMENT_WAIVER';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule LND_SETTLEMENT_WAIVER exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'LND_SETTLEMENT_WAIVER', 'Consumer Finance Settlement waiver', 'تنازل تسوية التمويل الاستهلاكي', 20, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    SELECT "PRODUCT_EVENT_RULE_ID" INTO v_wo FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'LND_WRITE_OFF'
     ORDER BY "IS_ACTIVE" DESC, "PRODUCT_EVENT_RULE_ID" DESC LIMIT 1;
    IF v_wo IS NULL THEN
      RAISE NOTICE 'rule LND_SETTLEMENT_WAIVER created (id %) WITHOUT lines: product CONSUMER_GOODS_FINANCE has no LND_WRITE_OFF to copy. Add its lines on the screen.', v_rule;
    ELSE
      INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                     "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                     "CREATED_BY", "CREATED_AT", "ROW_VERSION")
      SELECT v_rule, NULL, l."JOURNAL_NO", l."LINE_NO", l."DEBIT_CREDIT_CODE", replace(l."AMOUNT_CODE", '_WRITTEN_OFF', '_WAIVED'), l."ACCOUNT_SOURCE_CODE",
             CASE WHEN l."DEBIT_CREDIT_CODE" = 'D' AND l."AMOUNT_CODE" IN ('PRINCIPAL_WRITTEN_OFF', 'INTEREST_WRITTEN_OFF', 'LATE_FEE_WRITTEN_OFF', 'CHARGES_WRITTEN_OFF')
                  THEN v_discount ELSE l."ACCOUNT_ID" END,
             CASE WHEN l."DEBIT_CREDIT_CODE" = 'D' AND l."AMOUNT_CODE" IN ('PRINCIPAL_WRITTEN_OFF', 'INTEREST_WRITTEN_OFF', 'LATE_FEE_WRITTEN_OFF', 'CHARGES_WRITTEN_OFF')
                  THEN 'Waived by a settlement' ELSE l."DESCRIPTION_TEMPLATE" END,
             l."IS_ACTIVE", v_by, now(), 1
        FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" l
       WHERE l."PRODUCT_EVENT_RULE_ID" = v_wo AND l."RULE_CHARGE_ID" IS NULL AND l."AMOUNT_CODE" LIKE '%\_WRITTEN\_OFF';
      GET DIAGNOSTICS v_lines = ROW_COUNT;
      RAISE NOTICE 'rule LND_SETTLEMENT_WAIVER created (id %) with % lines copied from LND_WRITE_OFF', v_rule, v_lines;
    END IF;
  END IF;

  -- Part 4 -------------------------------------------------------------------------------------------------------------
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'LND_SETTLEMENT_WAIVER';
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_wo FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'LND_RECEIPT'
   ORDER BY "IS_ACTIVE" DESC, "PRODUCT_EVENT_RULE_ID" DESC LIMIT 1;
  FOR v_part IN SELECT unnest(ARRAY['PRINCIPAL', 'INTEREST', 'LATE_FEE', 'CHARGES', 'INSURANCE']) LOOP
    CONTINUE WHEN EXISTS (SELECT 1 FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" WHERE "PRODUCT_EVENT_RULE_ID" = v_rule AND "AMOUNT_CODE" = v_part || '_WAIVED');
    SELECT * INTO v_line FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES"
     WHERE "PRODUCT_EVENT_RULE_ID" = v_wo AND "AMOUNT_CODE" = v_part || '_PAID' AND "DEBIT_CREDIT_CODE" = 'C' AND "RULE_CHARGE_ID" IS NULL
     ORDER BY "IS_ACTIVE" DESC, "LINE_NO" LIMIT 1;
    IF v_line."PRODUCT_EVENT_RULE_ID" IS NULL THEN
      RAISE NOTICE '%_WAIVED: no line added, LND_RECEIPT has no credit line for %_PAID. Add it on the screen.', v_part, v_part;
      CONTINUE;
    END IF;
    SELECT COALESCE(MAX("LINE_NO"), 0) INTO v_lines FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" WHERE "PRODUCT_EVENT_RULE_ID" = v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, v_lines + 10, 'D', v_part || '_WAIVED', 'ACCOUNT', v_discount, 'Waived by a settlement', true, v_by, now(), 1),
           (v_rule, NULL, 1, v_lines + 20, 'C', v_part || '_WAIVED', v_line."ACCOUNT_SOURCE_CODE", v_line."ACCOUNT_ID", v_line."DESCRIPTION_TEMPLATE", true, v_by, now(), 1);
    RAISE NOTICE '%_WAIVED: lines added (DR 510105 / CR the account of %_PAID)', v_part, v_part;
  END LOOP;
END $$;

-- what was set up
SELECT p."PRODUCT_CODE", r."RULE_CODE", l."LINE_NO", l."DEBIT_CREDIT_CODE", l."ACCOUNT_SOURCE_CODE", a."ACCOUNT_CODE", a."ACCOUNT_NAME_EN", l."AMOUNT_CODE"
  FROM "ADM_PRODUCT_EVENT_RULES" r
  JOIN "ADM_PRODUCTS" p ON p."PRODUCT_ID" = r."PRODUCT_ID"
  LEFT JOIN "ADM_PRODUCT_EVENT_RULE_GL_LINES" l ON l."PRODUCT_EVENT_RULE_ID" = r."PRODUCT_EVENT_RULE_ID"
  LEFT JOIN "GL_ACCOUNTS" a ON a."ACCOUNT_ID" = l."ACCOUNT_ID"
 WHERE r."RULE_CODE" IN ('COL_LEGAL_FEE', 'COL_LEGAL_FEE_PAYMENT', 'LND_SETTLEMENT_WAIVER')
 ORDER BY p."PRODUCT_CODE", r."RULE_CODE", l."JOURNAL_NO", l."LINE_NO";
