-- =====================================================================================================================
-- Capitra Treasury step 1: the GL accounts of each bank (agreed with Ahmed, 10 Dec 2026)
-- Run in pgAdmin > Query Tool on CAPITRA_DB after the app has started once (so the migration TrsBankRateAndGl has run). Press F5.
-- Safe to run again. One block: any error changes nothing.
--
--   1. our current accounts get names that say what they are:
--        110102 Current Account at NBE - EGP
--        110106 Current Account at CIB - EGP
--        110107 Current Account at Banque Misr - EGP
--   2. three new GL accounts per bank, each copied from the first account under its parent (type, balance side, flags):
--        under 220000  220111 / 220112 / 220113  Bank Loan - NBE / CIB / Banque Misr - Principal   (liability)
--        under 210000  210111 / 210112 / 210113  Accrued Interest Payable - NBE / CIB / Banque Misr (liability)
--        under 510000  510111 / 510112 / 510113  Interest Expense - NBE / CIB / Banque Misr         (P&L)
--   3. each bank in Treasury is linked to its three accounts (Treasury > Banks shows their balances)
-- 110103, 110104, 110105, 220101, 220102, 220103 and 510101 are not touched.
-- =====================================================================================================================

DO $$
DECLARE
  v_by  text := 'SETUP';
  r     record;
  g     record;
  t     "GL_ACCOUNTS"%ROWTYPE;
  tv    "GL_COA_SEGMENT_VALUES"%ROWTYPE;
  v_sv  bigint;
  v_par bigint;
BEGIN
  -- 1. the current accounts
  FOR r IN SELECT * FROM (VALUES
      ('110102', 'Current Account at NBE - EGP', 'الحساب الجاري لدى البنك الأهلي المصري - جنيه'),
      ('110106', 'Current Account at CIB - EGP', 'الحساب الجاري لدى البنك التجاري الدولي - جنيه'),
      ('110107', 'Current Account at Banque Misr - EGP', 'الحساب الجاري لدى بنك مصر - جنيه')) AS x(code, en, ar)
  LOOP
    IF NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = r.code) THEN
      RAISE EXCEPTION 'GL account % was not found. Run setup-bank-gl-accounts.sql first. Nothing changed.', r.code;
    END IF;
    UPDATE "GL_ACCOUNTS" SET "ACCOUNT_NAME_EN" = r.en, "ACCOUNT_NAME_AR" = r.ar, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
     WHERE "ACCOUNT_CODE" = r.code AND "ACCOUNT_NAME_EN" <> r.en;
    UPDATE "GL_COA_SEGMENT_VALUES" v SET "VALUE_NAME_EN" = r.en, "VALUE_NAME_AR" = r.ar, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = v."ROW_VERSION" + 1
      FROM "GL_ACCOUNTS" a
     WHERE a."ACCOUNT_CODE" = r.code AND v."SEGMENT_VALUE_ID" = a."ACCOUNT_SEGMENT_VALUE_ID" AND v."VALUE_NAME_EN" <> r.en;
  END LOOP;

  -- 2. three accounts per bank
  FOR g IN SELECT * FROM (VALUES ('220000', '2201'), ('210000', '2101'), ('510000', '5101')) AS x(parent, prefix)
  LOOP
    SELECT "ACCOUNT_ID" INTO v_par FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = g.parent ORDER BY "ACCOUNT_ID" LIMIT 1;
    IF v_par IS NULL THEN
      RAISE EXCEPTION 'GL account % was not found. Nothing changed.', g.parent;
    END IF;
    SELECT * INTO t FROM "GL_ACCOUNTS"
     WHERE "PARENT_ACCOUNT_ID" = v_par AND "IS_POSTING_ALLOWED" AND NOT "IS_SUMMARY" AND "ACCOUNT_CODE" NOT LIKE g.prefix || '1_'
     ORDER BY "ACCOUNT_CODE" LIMIT 1;
    IF t."ACCOUNT_ID" IS NULL THEN
      RAISE EXCEPTION 'GL account % has no account under it to copy. Nothing changed.', g.parent;
    END IF;
    SELECT * INTO tv FROM "GL_COA_SEGMENT_VALUES" WHERE "SEGMENT_VALUE_ID" = t."ACCOUNT_SEGMENT_VALUE_ID";
    IF tv."SEGMENT_VALUE_ID" IS NULL THEN
      RAISE EXCEPTION 'GL account % has no NATURAL segment value. Nothing changed.', t."ACCOUNT_CODE";
    END IF;

    FOR r IN SELECT * FROM (VALUES
        ('11', 'NBE', 'NBE', 'البنك الأهلي المصري'),
        ('12', 'CIB', 'CIB', 'البنك التجاري الدولي'),
        ('13', 'BANQUE_MISR', 'Banque Misr', 'بنك مصر')) AS x(sfx, bank_code, en_name, ar_name)
    LOOP
      DECLARE
        v_code text := g.prefix || r.sfx;
        v_en   text := CASE g.parent WHEN '220000' THEN 'Bank Loan - ' || r.en_name || ' - Principal'
                                     WHEN '210000' THEN 'Accrued Interest Payable - ' || r.en_name
                                     ELSE 'Interest Expense - ' || r.en_name END;
        v_ar   text := CASE g.parent WHEN '220000' THEN 'قرض بنكي - ' || r.ar_name || ' - أصل القرض'
                                     WHEN '210000' THEN 'فوائد مستحقة الدفع - ' || r.ar_name
                                     ELSE 'مصروف فوائد - ' || r.ar_name END;
      BEGIN
        IF EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = v_code AND "ACCOUNT_NAME_EN" <> v_en) THEN
          RAISE EXCEPTION 'GL account % already exists with another name. Nothing changed.', v_code;
        END IF;

        INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID",
                                             "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                             "CREATED_BY", "CREATED_AT", "ROW_VERSION")
        SELECT tv."COA_SEGMENT_ID", v_code, v_en, v_ar, NULL, tv."PARENT_VALUE_ID",
               false, true, true, tv."EFFECTIVE_START_DATE", substr(v_code, 3)::bigint, v_by, now(), 1
         WHERE NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = v_code);
        SELECT "SEGMENT_VALUE_ID" INTO v_sv FROM "GL_COA_SEGMENT_VALUES" WHERE "COA_SEGMENT_ID" = tv."COA_SEGMENT_ID" AND "VALUE_CODE" = v_code;

        INSERT INTO "GL_ACCOUNTS" ("COA_ID", "ACCOUNT_CODE", "ACCOUNT_NAME_EN", "ACCOUNT_NAME_AR", "DESCRIPTION", "PARENT_ACCOUNT_ID",
                                   "ACCOUNT_SEGMENT_VALUE_ID", "ACCOUNT_TYPE", "NORMAL_BALANCE", "FINANCIAL_STATEMENT_CLASS", "CASH_FLOW_CLASS",
                                   "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_CONTROL_ACCOUNT", "IS_RECONCILIATION", "IS_BRANCH_REQUIRED",
                                   "IS_COST_CENTER_REQUIRED", "IS_BUSINESS_LINE_REQUIRED", "IS_MANUAL_JOURNAL_ALLOWED", "IS_SUBLEDGER_POSTING_ALLOWED",
                                   "IS_CURRENCY_REVALUATION", "IS_RETAINED_EARNINGS", "IS_ACTIVE", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
        SELECT t."COA_ID", v_code, v_en, v_ar, NULL, t."PARENT_ACCOUNT_ID",
               v_sv, t."ACCOUNT_TYPE", t."NORMAL_BALANCE", t."FINANCIAL_STATEMENT_CLASS", t."CASH_FLOW_CLASS",
               false, true, t."IS_CONTROL_ACCOUNT", t."IS_RECONCILIATION", t."IS_BRANCH_REQUIRED",
               t."IS_COST_CENTER_REQUIRED", t."IS_BUSINESS_LINE_REQUIRED", t."IS_MANUAL_JOURNAL_ALLOWED", t."IS_SUBLEDGER_POSTING_ALLOWED",
               t."IS_CURRENCY_REVALUATION", false, true, t."EFFECTIVE_START_DATE", substr(v_code, 3)::bigint, v_by, now(), 1
         WHERE NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = t."COA_ID" AND "ACCOUNT_CODE" = v_code);

        -- 3. the bank takes its account
        UPDATE "TRS_BANKS" SET
               "PRINCIPAL_GL_CODE"        = CASE WHEN g.parent = '220000' THEN v_code ELSE "PRINCIPAL_GL_CODE" END,
               "INTEREST_PAYABLE_GL_CODE" = CASE WHEN g.parent = '210000' THEN v_code ELSE "INTEREST_PAYABLE_GL_CODE" END,
               "INTEREST_EXPENSE_GL_CODE" = CASE WHEN g.parent = '510000' THEN v_code ELSE "INTEREST_EXPENSE_GL_CODE" END,
               "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
         WHERE "BANK_CODE" = r.bank_code;
      END;
    END LOOP;
  END LOOP;
END $$;

-- the result: each bank and its accounts
SELECT k."BANK_CODE", k."BANK_NAME_EN",
       k."PRINCIPAL_GL_CODE", p."ACCOUNT_NAME_EN" AS principal_account,
       k."INTEREST_PAYABLE_GL_CODE", i."ACCOUNT_NAME_EN" AS interest_payable_account,
       k."INTEREST_EXPENSE_GL_CODE", e."ACCOUNT_NAME_EN" AS interest_expense_account
  FROM "TRS_BANKS" k
  LEFT JOIN "GL_ACCOUNTS" p ON p."ACCOUNT_CODE" = k."PRINCIPAL_GL_CODE"
  LEFT JOIN "GL_ACCOUNTS" i ON i."ACCOUNT_CODE" = k."INTEREST_PAYABLE_GL_CODE"
  LEFT JOIN "GL_ACCOUNTS" e ON e."ACCOUNT_CODE" = k."INTEREST_EXPENSE_GL_CODE"
 ORDER BY k."BANK_CODE";
