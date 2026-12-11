-- =====================================================================================================================
-- Capitra Treasury: each bank's Accrued Facility Fees Payable account (Ahmed, 11 Dec 2026)
-- Run in pgAdmin > Query Tool on CAPITRA_DB after the app has started once (migration TrsLimitFees). Press F5.
-- Safe to run again. One block: any error changes nothing.
--
--   under 210000  210151  Accrued Facility Fees Payable - NBE          (liability)
--                 210152  Accrued Facility Fees Payable - CIB
--                 210153  Accrued Facility Fees Payable - Banque Misr
-- each copied from the bank's Accrued Interest Payable account (210111 / 210112 / 210113), and linked to the bank.
-- The limit fee itself is charged to the shared 510102 Facility Charges.
-- =====================================================================================================================

DO $$
DECLARE
  v_by text := 'SETUP';
  r    record;
  t    "GL_ACCOUNTS"%ROWTYPE;
  tv   "GL_COA_SEGMENT_VALUES"%ROWTYPE;
  v_sv bigint;
BEGIN
  IF NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '510102') THEN
    RAISE EXCEPTION 'GL account 510102 Facility Charges was not found. Nothing changed.';
  END IF;

  FOR r IN SELECT * FROM (VALUES
      ('NBE',         '210111', '210151', 'NBE',         'البنك الأهلي المصري'),
      ('CIB',         '210112', '210152', 'CIB',         'البنك التجاري الدولي'),
      ('BANQUE_MISR', '210113', '210153', 'Banque Misr', 'بنك مصر')) AS x(bank_code, from_code, code, en_name, ar_name)
  LOOP
    SELECT * INTO t FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = r.from_code ORDER BY "ACCOUNT_ID" LIMIT 1;
    IF t."ACCOUNT_ID" IS NULL THEN
      RAISE EXCEPTION 'GL account % was not found. Run setup-treasury-banks.sql first. Nothing changed.', r.from_code;
    END IF;
    SELECT * INTO tv FROM "GL_COA_SEGMENT_VALUES" WHERE "SEGMENT_VALUE_ID" = t."ACCOUNT_SEGMENT_VALUE_ID";
    IF EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = r.code
                  AND "ACCOUNT_NAME_EN" <> 'Accrued Facility Fees Payable - ' || r.en_name) THEN
      RAISE EXCEPTION 'GL account % already exists with another name. Nothing changed.', r.code;
    END IF;

    INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID",
                                         "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                         "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    SELECT tv."COA_SEGMENT_ID", r.code, 'Accrued Facility Fees Payable - ' || r.en_name, 'رسوم تسهيلات مستحقة الدفع - ' || r.ar_name, NULL,
           tv."PARENT_VALUE_ID", false, true, true, tv."EFFECTIVE_START_DATE", substr(r.code, 3)::bigint, v_by, now(), 1
     WHERE NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = r.code);
    SELECT "SEGMENT_VALUE_ID" INTO v_sv FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = r.code;

    INSERT INTO "GL_ACCOUNTS" ("COA_ID", "ACCOUNT_CODE", "ACCOUNT_NAME_EN", "ACCOUNT_NAME_AR", "DESCRIPTION", "PARENT_ACCOUNT_ID",
                               "ACCOUNT_SEGMENT_VALUE_ID", "ACCOUNT_TYPE", "NORMAL_BALANCE", "FINANCIAL_STATEMENT_CLASS", "CASH_FLOW_CLASS",
                               "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_CONTROL_ACCOUNT", "IS_RECONCILIATION", "IS_BRANCH_REQUIRED",
                               "IS_COST_CENTER_REQUIRED", "IS_BUSINESS_LINE_REQUIRED", "IS_MANUAL_JOURNAL_ALLOWED", "IS_SUBLEDGER_POSTING_ALLOWED",
                               "IS_CURRENCY_REVALUATION", "IS_RETAINED_EARNINGS", "IS_ACTIVE", "EFFECTIVE_START_DATE", "SORT_ORDER",
                               "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    SELECT t."COA_ID", r.code, 'Accrued Facility Fees Payable - ' || r.en_name, 'رسوم تسهيلات مستحقة الدفع - ' || r.ar_name, NULL, t."PARENT_ACCOUNT_ID",
           v_sv, t."ACCOUNT_TYPE", t."NORMAL_BALANCE", t."FINANCIAL_STATEMENT_CLASS", t."CASH_FLOW_CLASS",
           false, true, t."IS_CONTROL_ACCOUNT", t."IS_RECONCILIATION", t."IS_BRANCH_REQUIRED",
           t."IS_COST_CENTER_REQUIRED", t."IS_BUSINESS_LINE_REQUIRED", t."IS_MANUAL_JOURNAL_ALLOWED", t."IS_SUBLEDGER_POSTING_ALLOWED",
           t."IS_CURRENCY_REVALUATION", false, true, t."EFFECTIVE_START_DATE", substr(r.code, 3)::bigint, v_by, now(), 1
     WHERE NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = r.code);

    UPDATE "TRS_BANKS" SET "FEES_PAYABLE_GL_CODE" = r.code, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
     WHERE "BANK_CODE" = r.bank_code AND "FEES_PAYABLE_GL_CODE" IS DISTINCT FROM r.code;
  END LOOP;
END $$;

-- the result
SELECT k."BANK_CODE", k."FEES_PAYABLE_GL_CODE", a."ACCOUNT_NAME_EN"
  FROM "TRS_BANKS" k LEFT JOIN "GL_ACCOUNTS" a ON a."ACCOUNT_CODE" = k."FEES_PAYABLE_GL_CODE"
 ORDER BY k."BANK_CODE";
