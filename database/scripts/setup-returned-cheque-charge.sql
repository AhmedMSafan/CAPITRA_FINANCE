-- =====================================================================================================================
-- Capitra: GL of the returned cheque charge (Ahmed, 15 Dec 2026).
-- Run in pgAdmin > Query Tool on CAPITRA_DB after the app has started once. Press F5. Safe to run again: what exists is kept.
-- Needs: setup-collection-gl.sql (product COLLECTION, sequence COL, account 230104) and account 510102 Facility Charges.
--
-- Part 1: account 510103 Bank Charges (expense), copied from 510102 Facility Charges (same parent and type).
-- Part 2: journal category COL_CHQ_CHARGE and two rules of product COLLECTION (source COLLECTION), each linked to its action:
--   CHQ_RETURN_CHARGE          "Returned cheque charge"          amount CHARGE_AMOUNT
--       DR 510103 Bank Charges / CR the deposit bank account (its ERP account code in Treasury)
--   CHQ_RETURN_CHARGE_PAYMENT  "Returned cheque charge payment"  amount PAYMENT_AMOUNT
--       DR 230104 Customer Unallocated Receipts / CR 510103 Bank Charges (the expense is recovered)
-- The charge amount and whether the customer pays it back: Admin > Core Services > Collection > Collection Settings.
-- =====================================================================================================================

DO $$
DECLARE
  v_by      text := 'SETUP';
  v_from    date := DATE '2020-01-01';
  t         "GL_ACCOUNTS"%ROWTYPE;
  tv        "GL_COA_SEGMENT_VALUES"%ROWTYPE;
  v_sv      bigint;
  v_exp     bigint;
  v_liab    bigint;
  v_source  bigint;
  v_cat     bigint;
  v_product bigint;
  v_rule    bigint;
BEGIN
  -- Part 1 -------------------------------------------------------------------------------------------------------------
  SELECT * INTO t FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '510102' ORDER BY "ACCOUNT_ID" LIMIT 1;
  IF t."ACCOUNT_ID" IS NULL THEN
    RAISE EXCEPTION 'GL account 510102 Facility Charges was not found. Nothing changed.';
  END IF;
  IF EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = '510103' AND "ACCOUNT_NAME_EN" <> 'Bank Charges') THEN
    RAISE EXCEPTION 'GL account 510103 already exists with another name. Nothing changed.';
  END IF;
  SELECT * INTO tv FROM "GL_COA_SEGMENT_VALUES" WHERE "SEGMENT_VALUE_ID" = t."ACCOUNT_SEGMENT_VALUE_ID";

  INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID",
                                       "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT tv."COA_SEGMENT_ID", '510103', 'Bank Charges', 'مصروفات بنكية', NULL, tv."PARENT_VALUE_ID", false, true, true, tv."EFFECTIVE_START_DATE",
         103, v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = '510103');
  SELECT "SEGMENT_VALUE_ID" INTO v_sv FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = '510103';

  INSERT INTO "GL_ACCOUNTS" ("COA_ID", "ACCOUNT_CODE", "ACCOUNT_NAME_EN", "ACCOUNT_NAME_AR", "DESCRIPTION", "PARENT_ACCOUNT_ID",
                             "ACCOUNT_SEGMENT_VALUE_ID", "ACCOUNT_TYPE", "NORMAL_BALANCE", "FINANCIAL_STATEMENT_CLASS", "CASH_FLOW_CLASS",
                             "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_CONTROL_ACCOUNT", "IS_RECONCILIATION", "IS_BRANCH_REQUIRED",
                             "IS_COST_CENTER_REQUIRED", "IS_BUSINESS_LINE_REQUIRED", "IS_MANUAL_JOURNAL_ALLOWED", "IS_SUBLEDGER_POSTING_ALLOWED",
                             "IS_CURRENCY_REVALUATION", "IS_RETAINED_EARNINGS", "IS_ACTIVE", "EFFECTIVE_START_DATE", "SORT_ORDER",
                             "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT t."COA_ID", '510103', 'Bank Charges', 'مصروفات بنكية', 'Bank charges, e.g. returned cheques', t."PARENT_ACCOUNT_ID",
         v_sv, t."ACCOUNT_TYPE", t."NORMAL_BALANCE", t."FINANCIAL_STATEMENT_CLASS", t."CASH_FLOW_CLASS",
         false, true, t."IS_CONTROL_ACCOUNT", t."IS_RECONCILIATION", t."IS_BRANCH_REQUIRED",
         t."IS_COST_CENTER_REQUIRED", t."IS_BUSINESS_LINE_REQUIRED", t."IS_MANUAL_JOURNAL_ALLOWED", t."IS_SUBLEDGER_POSTING_ALLOWED",
         t."IS_CURRENCY_REVALUATION", false, true, t."EFFECTIVE_START_DATE", 103, v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = '510103');
  SELECT "ACCOUNT_ID" INTO v_exp FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = '510103';

  -- Part 2 -------------------------------------------------------------------------------------------------------------
  SELECT "ACCOUNT_ID" INTO v_liab FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '230104' ORDER BY "ACCOUNT_ID" LIMIT 1;
  IF v_liab IS NULL THEN
    RAISE EXCEPTION 'Account 230104 Customer Unallocated Receipts is missing. Run setup-charges-payment.sql first. Nothing changed.';
  END IF;
  SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'COLLECTION';
  IF v_product IS NULL THEN
    -- a core service: its own business line, in the database only (inactive: no screen lists it)
    INSERT INTO "ADM_LKP_BUSINESS_LINES" ("CODE", "NAME_EN", "NAME_AR", "DESCRIPTION", "DISPLAY_ORDER", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES ('COLLECTION', 'Collection', 'التحصيل', 'Core service, not a business line: used by its product in the database only.', 90, false, v_by, now(), 1)
    ON CONFLICT ("CODE") DO NOTHING;
    INSERT INTO "ADM_PRODUCTS" ("PRODUCT_CODE", "PRODUCT_NAME_EN", "PRODUCT_NAME_AR", "BUSINESS_LINE_CODE", "PRODUCT_TYPE_CODE", "GL_TRAN_SET_CODE",
                                "DEFAULT_CURRENCY_CODE", "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "IS_CORE_MODULE", "MPP_PV_RATE", "MPP_LATE_FEE_RATE",
                                "MPP_RESERVED_AMOUNT_PCT", "MPP_INVESTOR_PAYMENT_PCT", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES ('COLLECTION', 'Collection', 'التحصيل', 'COLLECTION', 'COLLECTION', 'COL', 'EGP', DATE '2020-01-01', true, true, 0, 0, 0, 0, v_by, now(), 1)
    RETURNING "PRODUCT_ID" INTO v_product;
    RAISE NOTICE 'product COLLECTION created';
  END IF;
  -- journal source COLLECTION (Collection, Cheques Wallet and Treasury each post under their own source, 16 Dec 2026); copied from FACTORING when missing
  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'COLLECTION';
  IF v_source IS NULL THEN
    INSERT INTO "GL_JOURNAL_SOURCES" ("SOURCE_CODE", "SOURCE_NAME_EN", "SOURCE_NAME_AR", "SOURCE_GROUP_CODE", "DESCRIPTION", "IS_SYSTEM_SOURCE",
                                      "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED",
                                      "IS_DUPLICATE_CHECK", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    SELECT 'COLLECTION', 'Collection', 'التحصيل', "SOURCE_GROUP_CODE", 'Collection: cheques collected, bank transfers and returned cheque charges', "IS_SYSTEM_SOURCE", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED",
           "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED", "IS_DUPLICATE_CHECK", true, v_by, now(), 1
      FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'FACTORING'
    RETURNING "SOURCE_ID" INTO v_source;
  END IF;
  IF v_source IS NULL THEN
    RAISE EXCEPTION 'GL journal source COLLECTION is missing (and no FACTORING source to copy it from). Nothing changed.';
  END IF;

  INSERT INTO "GL_TRAN_SET_SEQUENCES" ("MODULE_CODE", "YEAR_NO", "APP_CODE", "MODULE_NAME_EN", "LAST_NO", "DIGITS", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT 'COL', 2026, 'COL', 'Collection and Repayments', 0, 8, true, v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_TRAN_SET_SEQUENCES" WHERE "MODULE_CODE" = 'COL');

  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT 'COL_CHQ_CHARGE', 'Returned Cheque Charges', 'مصروفات الشيكات المرتدة', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
         'The bank''s charge of a returned cheque, and its payment back by the customer.', v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_CHQ_CHARGE');
  SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_CHQ_CHARGE';

  -- the charge
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'CHQ_RETURN_CHARGE';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule CHQ_RETURN_CHARGE exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'CHQ_RETURN_CHARGE', 'Returned cheque charge', 'مصروف الشيك المرتد', 3, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, 10, 'D', 'CHARGE_AMOUNT', 'ACCOUNT', v_exp, 'Bank charge: returned cheque', true, v_by, now(), 1),
           (v_rule, NULL, 1, 20, 'C', 'CHARGE_AMOUNT', 'BANK_ACCOUNT', NULL, 'Taken by the bank from the deposit account', true, v_by, now(), 1);
    RAISE NOTICE 'rule CHQ_RETURN_CHARGE created (id %)', v_rule;
  END IF;
  INSERT INTO "ADM_PRODUCT_ACTIONS" ("PRODUCT_ID", "ACTION_CODE", "PRODUCT_EVENT_RULE_ID", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  VALUES (v_product, 'CHQ_RETURN_CHARGE', v_rule, true, v_by, now(), 1)
  ON CONFLICT ("ACTION_CODE") DO NOTHING;

  -- its payment back by the customer
  v_rule := NULL;
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'CHQ_RETURN_CHARGE_PAYMENT';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule CHQ_RETURN_CHARGE_PAYMENT exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'CHQ_RETURN_CHARGE_PAYMENT', 'Returned cheque charge payment', 'سداد مصروف الشيك المرتد', 4, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, 10, 'D', 'PAYMENT_AMOUNT', 'ACCOUNT', v_liab, 'Paid from the customer''s receipts', true, v_by, now(), 1),
           (v_rule, NULL, 1, 20, 'C', 'PAYMENT_AMOUNT', 'ACCOUNT', v_exp, 'Bank charge recovered from the customer', true, v_by, now(), 1);
    RAISE NOTICE 'rule CHQ_RETURN_CHARGE_PAYMENT created (id %)', v_rule;
  END IF;
  INSERT INTO "ADM_PRODUCT_ACTIONS" ("PRODUCT_ID", "ACTION_CODE", "PRODUCT_EVENT_RULE_ID", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  VALUES (v_product, 'CHQ_RETURN_CHARGE_PAYMENT', v_rule, true, v_by, now(), 1)
  ON CONFLICT ("ACTION_CODE") DO NOTHING;
END $$;

-- what was set up
SELECT x."ACTION_CODE", r."RULE_CODE", l."LINE_NO", l."DEBIT_CREDIT_CODE", l."ACCOUNT_SOURCE_CODE", a."ACCOUNT_CODE", a."ACCOUNT_NAME_EN", l."AMOUNT_CODE"
  FROM "ADM_PRODUCT_ACTIONS" x
  LEFT JOIN "ADM_PRODUCT_EVENT_RULES" r ON r."PRODUCT_EVENT_RULE_ID" = x."PRODUCT_EVENT_RULE_ID"
  LEFT JOIN "ADM_PRODUCT_EVENT_RULE_GL_LINES" l ON l."PRODUCT_EVENT_RULE_ID" = r."PRODUCT_EVENT_RULE_ID"
  LEFT JOIN "GL_ACCOUNTS" a ON a."ACCOUNT_ID" = l."ACCOUNT_ID"
 WHERE x."ACTION_CODE" IN ('CHQ_RETURN_CHARGE', 'CHQ_RETURN_CHARGE_PAYMENT')
 ORDER BY x."ACTION_CODE", l."LINE_NO";
