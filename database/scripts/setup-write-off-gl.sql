-- =====================================================================================================================
-- Capitra: GL rules of the write-off and of the recovery after it (Ahmed, 23 Dec 2026), for product CONSUMER_GOODS_FINANCE.
-- Run in pgAdmin > Query Tool on CAPITRA_DB after setup-lending-gl.sql, the LND_RECEIPT and LND_EOD rules, and setup-provision-gl.sql. Press F5.
-- Safe to run again: a rule that exists is not touched, except the three write-off debits that must use the provision (Part 3).
-- The accounts are taken from your own rules, so they match what the finance was booked on:
--   loans receivable, interest receivable, late fee receivable, charges receivable, insurance  = the credit of PRINCIPAL_PAID, INTEREST_PAID,
--     LATE_FEE_PAID, CHARGES_PAID, INSURANCE_PAID in LND_RECEIPT
--   interest suspense, late fee suspense                                                      = the credit of INTEREST_SUSPENDED, LATE_FEE_SUSPENDED in LND_EOD
--   customer credit balance                                                                   = CREDIT_KEPT_AMOUNT in LND_RECEIPT; the bank line as in LND_RECEIPT
--   Provision for Doubtful Finances                                                           = made by setup-provision-gl.sql
--   Write-off Expense (new, beside Provision Expense) and Recovery Income (new, beside interest income), at the first free code
--
-- Part 1: rule LND_WRITE_OFF "Consumer Finance Write-off", journal 1, a debit and a credit line each:
--   PRINCIPAL_WRITTEN_OFF          DR Provision for Doubtful Finances / CR loans receivable        (the provision is used)
--   INTEREST_WRITTEN_OFF           DR Provision for Doubtful Finances / CR interest receivable     (taken to income before: provisioned)
--   LATE_FEE_WRITTEN_OFF           DR Provision for Doubtful Finances / CR late fee receivable     (taken to income before: provisioned)
--   INTEREST_SUSPENSE_WRITTEN_OFF  DR interest suspense               / CR interest receivable     (never income: no provision needed)
--   LATE_FEE_SUSPENSE_WRITTEN_OFF  DR late fee suspense               / CR late fee receivable
--   CHARGES_WRITTEN_OFF            DR Write-off Expense               / CR charges receivable
--   INSURANCE_WRITTEN_OFF          DR Write-off Expense               / CR the insurance account used on receipt
-- Example, 100,000 principal provisioned in full: DR Provision for Doubtful Finances 100,000 / CR Loans receivable 100,000 (no P&L that month).
-- Part 2: rule LND_RECOVERY "Consumer Finance Recovery", journal 1 (money received on a written-off finance; it stays written off):
--   DR the bank account (as LND_RECEIPT)  BANK_RECEIPT_AMOUNT    DR customer credit balance  CREDIT_USED_AMOUNT
--   CR Recovery Income                    RECOVERY_AMOUNT        CR customer credit balance  CREDIT_KEPT_AMOUNT
-- Example, 20,000 received on a written-off finance: DR Bank 20,000 / CR Recovery Income 20,000.
-- Part 3: when LND_WRITE_OFF already exists, the debits of PRINCIPAL_, INTEREST_ and LATE_FEE_WRITTEN_OFF are pointed to the provision.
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

-- The account of a line of one of the product's rules: (rule code, amount code, D or C).
CREATE OR REPLACE FUNCTION pg_temp.cap_line_account(p_product bigint, p_rule text, p_amount text, p_dc text) RETURNS bigint LANGUAGE sql AS $f$
  SELECT l."ACCOUNT_ID" FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" l JOIN "ADM_PRODUCT_EVENT_RULES" r ON r."PRODUCT_EVENT_RULE_ID" = l."PRODUCT_EVENT_RULE_ID"
   WHERE r."PRODUCT_ID" = p_product AND r."RULE_CODE" = p_rule AND l."AMOUNT_CODE" = p_amount AND l."DEBIT_CREDIT_CODE" = p_dc AND l."IS_ACTIVE"
     AND l."ACCOUNT_ID" IS NOT NULL
   ORDER BY l."LINE_NO" LIMIT 1
$f$;

DO $$
DECLARE
  v_by        text := 'SETUP';
  v_from      date := DATE '2020-01-01';
  v_product   bigint;
  v_source    bigint;
  v_cat       bigint;
  v_rule      bigint;
  v_loans     bigint;
  v_int       bigint;
  v_fee       bigint;
  v_chg       bigint;
  v_ins       bigint;
  v_int_susp  bigint;
  v_fee_susp  bigint;
  v_credit    bigint;
  v_prov      bigint;
  v_wo_exp    bigint;
  v_rec_inc   bigint;
  v_int_inc   bigint;
  v_bank      record;
  v_code      text;
  n           int;
BEGIN
  SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'CONSUMER_GOODS_FINANCE';
  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CONSUMER_FINANCE';
  IF v_product IS NULL OR v_source IS NULL THEN
    RAISE EXCEPTION 'Product CONSUMER_GOODS_FINANCE or journal source CONSUMER_FINANCE is missing. Run setup-lending-gl.sql first.';
  END IF;

  -- the accounts, from the product's own rules
  v_loans    := pg_temp.cap_line_account(v_product, 'LND_RECEIPT', 'PRINCIPAL_PAID', 'C');
  v_int      := pg_temp.cap_line_account(v_product, 'LND_RECEIPT', 'INTEREST_PAID', 'C');
  v_fee      := pg_temp.cap_line_account(v_product, 'LND_RECEIPT', 'LATE_FEE_PAID', 'C');
  v_chg      := pg_temp.cap_line_account(v_product, 'LND_RECEIPT', 'CHARGES_PAID', 'C');
  v_ins      := pg_temp.cap_line_account(v_product, 'LND_RECEIPT', 'INSURANCE_PAID', 'C');
  v_credit   := pg_temp.cap_line_account(v_product, 'LND_RECEIPT', 'CREDIT_KEPT_AMOUNT', 'C');
  v_int_susp := pg_temp.cap_line_account(v_product, 'LND_EOD', 'INTEREST_SUSPENDED', 'C');
  v_fee_susp := pg_temp.cap_line_account(v_product, 'LND_EOD', 'LATE_FEE_SUSPENDED', 'C');
  v_int_inc  := pg_temp.cap_line_account(v_product, 'LND_EOD', 'INTEREST_ACCRUED', 'C');
  SELECT "ACCOUNT_ID" INTO v_prov FROM "GL_ACCOUNTS" WHERE "ACCOUNT_NAME_EN" = 'Provision for Doubtful Finances' ORDER BY "ACCOUNT_ID" LIMIT 1;
  IF v_loans IS NULL OR v_int IS NULL OR v_fee IS NULL OR v_credit IS NULL THEN
    RAISE EXCEPTION 'Rule LND_RECEIPT needs active lines with accounts for PRINCIPAL_PAID, INTEREST_PAID, LATE_FEE_PAID and CREDIT_KEPT_AMOUNT. Nothing changed.';
  END IF;
  IF v_int_susp IS NULL OR v_fee_susp IS NULL OR v_int_inc IS NULL THEN
    RAISE EXCEPTION 'Rule LND_EOD needs active lines with accounts for INTEREST_ACCRUED, INTEREST_SUSPENDED and LATE_FEE_SUSPENDED. Nothing changed.';
  END IF;
  IF v_prov IS NULL THEN
    RAISE EXCEPTION 'Account "Provision for Doubtful Finances" was not found. Run setup-provision-gl.sql first. Nothing changed.';
  END IF;

  -- Write-off Expense beside Provision Expense, Recovery Income beside the interest income, at the first free code
  SELECT "ACCOUNT_CODE" INTO v_code FROM "GL_ACCOUNTS" WHERE "ACCOUNT_NAME_EN" = 'Provision Expense' ORDER BY "ACCOUNT_ID" LIMIT 1;
  IF v_code IS NULL THEN RAISE EXCEPTION 'Account "Provision Expense" was not found. Run setup-provision-gl.sql first. Nothing changed.'; END IF;
  v_wo_exp := pg_temp.cap_account(v_code, pg_temp.cap_free_code(v_code, 'Write-off Expense', v_code::int + 1), 'Write-off Expense', 'مصروف الإعدام',
                                  'Charges and insurance written off with a finance', 107);
  SELECT "ACCOUNT_CODE" INTO v_code FROM "GL_ACCOUNTS" WHERE "ACCOUNT_ID" = v_int_inc;
  v_rec_inc := pg_temp.cap_account(v_code, pg_temp.cap_free_code(v_code, 'Recovery Income', v_code::int + 1), 'Recovery Income', 'إيرادات المستردات',
                                   'Money received on written-off finances', 120);
  RAISE NOTICE 'Write-off Expense: %, Recovery Income: %',
    (SELECT "ACCOUNT_CODE" FROM "GL_ACCOUNTS" WHERE "ACCOUNT_ID" = v_wo_exp), (SELECT "ACCOUNT_CODE" FROM "GL_ACCOUNTS" WHERE "ACCOUNT_ID" = v_rec_inc);

  -- Part 1 -------------------------------------------------------------------------------------------------------------
  SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'LND_WRITE_OFF';
  IF v_cat IS NULL THEN RAISE EXCEPTION 'Journal category LND_WRITE_OFF is missing. Run setup-lending-gl.sql first.'; END IF;
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'LND_WRITE_OFF';
  IF v_rule IS NULL THEN
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'LND_WRITE_OFF', 'Consumer Finance Write-off', 'إعدام التمويل', 30, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE", "AMOUNT_CODE",
                                                   "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    SELECT v_rule, NULL, 1, x.line, x.dc, x.amount, 'ACCOUNT', x.account, x.descr, true, v_by, now(), 1
      FROM (VALUES
        (10, 'D', 'PRINCIPAL_WRITTEN_OFF', v_prov, 'Principal written off: provision used'),
        (20, 'C', 'PRINCIPAL_WRITTEN_OFF', v_loans, 'Principal written off'),
        (30, 'D', 'INTEREST_WRITTEN_OFF', v_prov, 'Interest written off: provision used'),
        (40, 'C', 'INTEREST_WRITTEN_OFF', v_int, 'Interest written off'),
        (50, 'D', 'LATE_FEE_WRITTEN_OFF', v_prov, 'Late fees written off: provision used'),
        (60, 'C', 'LATE_FEE_WRITTEN_OFF', v_fee, 'Late fees written off'),
        (70, 'D', 'INTEREST_SUSPENSE_WRITTEN_OFF', v_int_susp, 'Interest in suspense written off'),
        (80, 'C', 'INTEREST_SUSPENSE_WRITTEN_OFF', v_int, 'Interest in suspense written off'),
        (90, 'D', 'LATE_FEE_SUSPENSE_WRITTEN_OFF', v_fee_susp, 'Late fees in suspense written off'),
        (100, 'C', 'LATE_FEE_SUSPENSE_WRITTEN_OFF', v_fee, 'Late fees in suspense written off'),
        (110, 'D', 'CHARGES_WRITTEN_OFF', v_wo_exp, 'Charges written off'),
        (120, 'C', 'CHARGES_WRITTEN_OFF', v_chg, 'Charges written off'),
        (130, 'D', 'INSURANCE_WRITTEN_OFF', v_wo_exp, 'Insurance written off'),
        (140, 'C', 'INSURANCE_WRITTEN_OFF', v_ins, 'Insurance written off')
      ) x(line, dc, amount, account, descr)
     WHERE x.account IS NOT NULL
       AND (x.amount NOT IN ('CHARGES_WRITTEN_OFF') OR v_chg IS NOT NULL)
       AND (x.amount NOT IN ('INSURANCE_WRITTEN_OFF') OR v_ins IS NOT NULL);
    RAISE NOTICE 'rule LND_WRITE_OFF created (id %)', v_rule;
    IF v_chg IS NULL THEN RAISE NOTICE 'LND_RECEIPT has no CHARGES_PAID line: add the CHARGES_WRITTEN_OFF lines by hand if charges can be written off.'; END IF;
    IF v_ins IS NULL THEN RAISE NOTICE 'LND_RECEIPT has no INSURANCE_PAID line: add the INSURANCE_WRITTEN_OFF lines by hand if insurance can be written off.'; END IF;
  ELSE
    -- Part 3: the three debits that must use the provision
    UPDATE "ADM_PRODUCT_EVENT_RULE_GL_LINES" SET "ACCOUNT_SOURCE_CODE" = 'ACCOUNT', "ACCOUNT_ID" = v_prov, "UPDATED_BY" = v_by, "UPDATED_AT" = now(),
           "ROW_VERSION" = "ROW_VERSION" + 1
     WHERE "PRODUCT_EVENT_RULE_ID" = v_rule AND "DEBIT_CREDIT_CODE" = 'D'
       AND "AMOUNT_CODE" IN ('PRINCIPAL_WRITTEN_OFF', 'INTEREST_WRITTEN_OFF', 'LATE_FEE_WRITTEN_OFF') AND "ACCOUNT_ID" IS DISTINCT FROM v_prov;
    GET DIAGNOSTICS n = ROW_COUNT;
    RAISE NOTICE 'rule LND_WRITE_OFF exists (id %): % debit line(s) pointed to the provision', v_rule, n;
  END IF;

  -- Part 2 -------------------------------------------------------------------------------------------------------------
  SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'LND_RECOVERY';
  IF v_cat IS NULL THEN RAISE EXCEPTION 'Journal category LND_RECOVERY is missing. Run setup-lending-gl.sql first.'; END IF;
  SELECT l."ACCOUNT_SOURCE_CODE" AS src, l."ACCOUNT_ID" AS acc INTO v_bank
    FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" l JOIN "ADM_PRODUCT_EVENT_RULES" r ON r."PRODUCT_EVENT_RULE_ID" = l."PRODUCT_EVENT_RULE_ID"
   WHERE r."PRODUCT_ID" = v_product AND r."RULE_CODE" = 'LND_RECEIPT' AND l."AMOUNT_CODE" = 'BANK_RECEIPT_AMOUNT' AND l."DEBIT_CREDIT_CODE" = 'D' AND l."IS_ACTIVE"
   ORDER BY l."LINE_NO" LIMIT 1;
  IF NOT FOUND THEN RAISE EXCEPTION 'Rule LND_RECEIPT needs an active BANK_RECEIPT_AMOUNT debit line. Nothing changed.'; END IF;
  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'LND_RECOVERY';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule LND_RECOVERY exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'LND_RECOVERY', 'Consumer Finance Recovery', 'استرداد التمويل المعدوم', 35, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE", "AMOUNT_CODE",
                                                   "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, 10, 'D', 'BANK_RECEIPT_AMOUNT', v_bank.src, v_bank.acc, 'Recovery received', true, v_by, now(), 1),
           (v_rule, NULL, 1, 20, 'D', 'CREDIT_USED_AMOUNT', 'ACCOUNT', v_credit, 'Customer credit used', true, v_by, now(), 1),
           (v_rule, NULL, 1, 30, 'C', 'RECOVERY_AMOUNT', 'ACCOUNT', v_rec_inc, 'Recovery on a written-off finance', true, v_by, now(), 1),
           (v_rule, NULL, 1, 40, 'C', 'CREDIT_KEPT_AMOUNT', 'ACCOUNT', v_credit, 'Customer credit kept', true, v_by, now(), 1);
    RAISE NOTICE 'rule LND_RECOVERY created (id %)', v_rule;
  END IF;
  RAISE NOTICE 'Done.';
END $$;
