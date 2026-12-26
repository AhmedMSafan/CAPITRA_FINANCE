-- =====================================================================================================================
-- Capitra: start Treasury again from scratch (Ahmed, 11 Dec 2026)
-- Run in pgAdmin > Query Tool on CAPITRA_DB, AFTER reset-all-portfolios.sql (which empties every GL entry, the finances and
-- the GL balances, and sets the CAP-<module> counters back to 0). Press F5. Safe to run again. This cannot be undone.
--
-- Emptied: every facility, tranche, sublimit (and its business lines and movements), bank rule, repayment plan, run-off
--          option and facility calendar day; the Treasury funding of disbursements and the supplier transfers; each current
--          account's history (its own balance goes back to 0).
-- Kept:    the banks (with their default rate and their three GL accounts), our current accounts at the banks, the rate
--          indexes, the chart of accounts and every other set-up.
-- =====================================================================================================================
BEGIN;

TRUNCATE TABLE "TRS_SUPPLIER_TRANSFERS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_DISBURSEMENT_FUNDINGS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_SUBLIMIT_MOVEMENTS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_TRANCHE_ACCRUALS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_FACILITY_FEE_ACCRUALS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_SUBLIMIT_SCOPES" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_FACILITY_SUBLIMITS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_FACILITY_TRANCHES" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_BANK_RULES" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_FACILITY_REPAYMENT_PLANS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_FACILITY_RUNOFF_OPTIONS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_FACILITY_CALENDAR_DAYS" RESTART IDENTITY CASCADE;
TRUNCATE TABLE "TRS_CREDIT_FACILITIES" RESTART IDENTITY CASCADE;
-- each current account's history, and its own balance back to 0
TRUNCATE TABLE "TRS_BANK_ACCOUNT_MOVEMENTS" RESTART IDENTITY CASCADE;
UPDATE "TRS_BANK_ACCOUNTS" SET "CURRENT_BALANCE" = 0, "ROW_VERSION" = "ROW_VERSION" + 1 WHERE "CURRENT_BALANCE" <> 0;

-- the Treasury counter starts again at 1 (CAP-TRS-{year}-00000001)
UPDATE "GL_TRAN_SET_SEQUENCES" SET "LAST_NO" = 0, "ROW_VERSION" = "ROW_VERSION" + 1 WHERE "MODULE_CODE" = 'TRS';

COMMIT;

-- the result: what is left in Treasury
SELECT k."BANK_CODE", k."BANK_NAME_EN",
       (SELECT count(*) FROM "TRS_BANK_ACCOUNTS" a WHERE a."BANK_ID" = k."BANK_ID") AS current_accounts,
       (SELECT count(*) FROM "TRS_CREDIT_FACILITIES" f WHERE f."BANK_ID" = k."BANK_ID") AS facilities,
       k."PRINCIPAL_GL_CODE", k."INTEREST_PAYABLE_GL_CODE", k."INTEREST_EXPENSE_GL_CODE"
  FROM "TRS_BANKS" k ORDER BY k."BANK_CODE";
