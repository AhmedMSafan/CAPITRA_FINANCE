-- =====================================================================================================================
-- Capitra: GL of the month-end provision for doubtful finances (Ahmed, 23 Dec 2026).
-- Run in pgAdmin > Query Tool on CAPITRA_DB after the app has started once. Press F5. Safe to run again: what exists is kept.
-- Needs: setup-lending-gl.sql (product CONSUMER_GOODS_FINANCE, journal source CONSUMER_FINANCE) and accounts 510102 and 120801.
--
-- Part 1: accounts, each copied from a sibling (same parent and type), at the first free code (shown in Messages):
--   Provision Expense                   from 510106 up (copied from 510102, an expense)
--   Provision for Doubtful Finances     from 120809 up (copied from 120801, deducted from the finances: its normal balance is a credit)
-- Part 2: journal category LND_PROVISION and rule LND_PROVISION "Consumer Finance Provision" of product CONSUMER_GOODS_FINANCE, journal 1:
--   PROVISION_CHARGED   DR 510106 Provision Expense                 / CR 120809 Provision for Doubtful Finances   (more provision)
--   PROVISION_RELEASED  DR 120809 Provision for Doubtful Finances   / CR 510106 Provision Expense                 (provision no longer needed)
-- Example, a finance of 50,000 moving from bucket 2 (10%) to bucket 4 (50%): DR Provision Expense 20,000 / CR Provision for Doubtful Finances 20,000.
--
-- At write-off the provision is used: point the debit of PRINCIPAL_WRITTEN_OFF in the product's rule LND_WRITE_OFF to 120809
-- (Admin > Product Event Rules), so the write-off takes the loss from the provision and not from the P&L again.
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

-- The code to use: the account of that name under the sibling's parent if there is one, else the first free code from p_start up.
CREATE OR REPLACE FUNCTION pg_temp.cap_free_code(p_from text, p_en text, p_start int) RETURNS text LANGUAGE plpgsql AS $f$
DECLARE
  t   "GL_ACCOUNTS"%ROWTYPE;
  v_c text;
  n   int := p_start;
BEGIN
  SELECT * INTO t FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = p_from ORDER BY "ACCOUNT_ID" LIMIT 1;
  IF t."ACCOUNT_ID" IS NULL THEN
    RAISE EXCEPTION 'GL account % was not found. Nothing changed.', p_from;
  END IF;
  SELECT "ACCOUNT_CODE" INTO v_c FROM "GL_ACCOUNTS"
   WHERE "COA_ID" = t."COA_ID" AND "PARENT_ACCOUNT_ID" IS NOT DISTINCT FROM t."PARENT_ACCOUNT_ID" AND "ACCOUNT_NAME_EN" = p_en LIMIT 1;
  IF v_c IS NOT NULL THEN RETURN v_c; END IF;
  LOOP
    v_c := n::text;
    EXIT WHEN NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = v_c)
          AND NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" sv JOIN "GL_COA_SEGMENT_VALUES" fv ON fv."SEGMENT_VALUE_ID" = t."ACCOUNT_SEGMENT_VALUE_ID"
                           WHERE sv."COA_SEGMENT_ID" = fv."COA_SEGMENT_ID" AND sv."VALUE_CODE" = v_c);
    n := n + 1;
    IF n % 100 = 0 THEN RAISE EXCEPTION 'No free code after % under the parent of %. Nothing changed.', p_start, p_from; END IF;
  END LOOP;
  RETURN v_c;
END $f$;

DO $$
DECLARE
  v_by      text := 'SETUP';
  v_from    date := DATE '2020-01-01';
  v_expense bigint;
  v_prov    bigint;
  v_source  bigint;
  v_cat     bigint;
  v_product bigint;
  v_rule    bigint;
  v_exp_code  text;
  v_prov_code text;
BEGIN
  -- Part 1 -------------------------------------------------------------------------------------------------------------
  -- the first free code under each parent (or the account already made by an earlier run)
  v_exp_code  := pg_temp.cap_free_code('510102', 'Provision Expense', 510106);
  v_prov_code := pg_temp.cap_free_code('120801', 'Provision for Doubtful Finances', 120809);
  RAISE NOTICE 'Provision Expense: %, Provision for Doubtful Finances: %', v_exp_code, v_prov_code;
  v_expense := pg_temp.cap_account('510102', v_exp_code, 'Provision Expense', 'مصروف المخصصات', 'Provision for doubtful finances charged to the P&L', 106);
  v_prov    := pg_temp.cap_account('120801', v_prov_code, 'Provision for Doubtful Finances', 'مخصص التمويلات المشكوك في تحصيلها',
                                   'Deducted from the finances: the expected losses booked by the month-end provisioning', 109);
  UPDATE "GL_ACCOUNTS" SET "NORMAL_BALANCE" = (SELECT "NORMAL_BALANCE" FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '230104' ORDER BY "ACCOUNT_ID" LIMIT 1)
   WHERE "ACCOUNT_ID" = v_prov AND EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '230104');

  -- Part 2 -------------------------------------------------------------------------------------------------------------
  SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'CONSUMER_GOODS_FINANCE';
  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CONSUMER_FINANCE';
  IF v_product IS NULL OR v_source IS NULL THEN
    RAISE EXCEPTION 'Product CONSUMER_GOODS_FINANCE or journal source CONSUMER_FINANCE is missing. Run setup-lending-gl.sql first.';
  END IF;

  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT 'LND_PROVISION', 'Consumer Finance Provision', 'مخصصات التمويل الاستهلاكي', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
         'The month-end provision for doubtful finances: more provision, or provision released.', v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'LND_PROVISION');
  SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'LND_PROVISION';

  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'LND_PROVISION';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule LND_PROVISION exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'LND_PROVISION', 'Consumer Finance Provision', 'مخصصات التمويل الاستهلاكي', 25, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, 10, 'D', 'PROVISION_CHARGED', 'ACCOUNT', v_expense, 'Provision for doubtful finances', true, v_by, now(), 1),
           (v_rule, NULL, 1, 20, 'C', 'PROVISION_CHARGED', 'ACCOUNT', v_prov, 'Provision for doubtful finances', true, v_by, now(), 1),
           (v_rule, NULL, 1, 30, 'D', 'PROVISION_RELEASED', 'ACCOUNT', v_prov, 'Provision released', true, v_by, now(), 1),
           (v_rule, NULL, 1, 40, 'C', 'PROVISION_RELEASED', 'ACCOUNT', v_expense, 'Provision released', true, v_by, now(), 1);
    RAISE NOTICE 'rule LND_PROVISION created (id %)', v_rule;
  END IF;
  RAISE NOTICE 'Done. Point the debit of PRINCIPAL_WRITTEN_OFF in LND_WRITE_OFF to % so a write-off uses the provision.', v_prov_code;
END $$;
