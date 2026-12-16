-- =====================================================================================================================
-- Capitra: GL setup of Consumer Finance, for the loan payout (rule LND_DISBURSE) and the
-- customer receipt (rule LND_RECEIPT), end of day (rule LND_EOD), write-off (rule LND_WRITE_OFF) and recovery (rule LND_RECOVERY).
-- Run in pgAdmin > Query Tool on CAPITRA_DB. Press F5. Safe to run again: what exists is kept.
-- Needs: migrate-lending-disbursement.sql.
--
-- HOW TO RUN
--   a) Leave v_apply = false and run: the Messages tab shows what will be added. Nothing changes.
--   b) If it looks right, set v_apply = true and run again.
--
-- It adds, when missing:
--   1. the business line segment value CONSUMER_FINANCE (copied from FACTORING), so consumer finance postings carry it
--   2. the GL journal source CONSUMER_FINANCE (copied from FACTORING) and its journal categories LND_DISBURSEMENT "Consumer Finance Disbursement"
--      LND_RECEIPT "Consumer Finance Receipt", LND_EOD "Consumer Finance End of Day", LND_WRITE_OFF "Consumer Finance Write-off" and LND_RECOVERY "Consumer Finance Recovery"
--
-- Then, for each lending product (Administration > Product Catalog, business line Consumer Finance), add in
-- Administration > Product Event Rules a rule with code LND_DISBURSE, journal source CONSUMER_FINANCE, category LND_DISBURSEMENT:
--   journal 1, line 1: DEBIT  the loans receivable account                  amount PRINCIPAL_AMOUNT
--   journal 1, line 2: CREDIT account source "GL account of the bank account" amount NET_PAYOUT_AMOUNT
--   and for each charge taken at payout (timing "Deduct From Disbursement", e.g. an admin fee of 2% on LOAN_AMOUNT):
--   journal 1:         CREDIT fee income (CHARGE_IMMEDIATE) or unearned fee income (CHARGE_DEFERRED)
-- Example, a loan of 50,000 with a 2% admin fee earned at once:
--   DR Loans receivable 50,000.00 / CR Bank 49,000.00 / CR Fee income 1,000.00
--
-- and a rule with code LND_RECEIPT, journal source CONSUMER_FINANCE, category LND_RECEIPT, all in journal 1:
--   DEBIT  account source "GL account of the bank account" BANK_RECEIPT_AMOUNT  (each bank account the money came into)
--   DEBIT  customer credit balance (liability)             CREDIT_USED_AMOUNT
--   CREDIT late fee receivable LATE_FEE_PAID, charges receivable CHARGES_PAID, insurance payable INSURANCE_PAID,
--          interest receivable INTEREST_PAID, loans receivable PRINCIPAL_PAID
--   CREDIT customer credit balance (liability)             CREDIT_KEPT_AMOUNT   (money beyond what is due on the value date)
--   CREDIT prepayment fee income                           PREPAYMENT_FEE_AMOUNT (the fee of a part prepayment or early settlement;
--                                                          needed only when a product charges one)
-- Example, 3,000 received against 2,000 interest and 4,800 principal due: DR Bank 3,000 / CR Interest receivable 2,000 /
--   CR Loans receivable 1,000.
--
-- and a rule with code LND_EOD, journal source CONSUMER_FINANCE, category LND_EOD, all in journal 1, a debit and a credit line for each:
--   INTEREST_ACCRUED        DR interest receivable  / CR interest income        (each day's interest, loan accruing)
--   INTEREST_SUSPENDED      DR interest receivable  / CR interest suspense      (each day's interest, loan in non-accrual)
--   LATE_FEE_CHARGED        DR late fee receivable  / CR late fee income
--   LATE_FEE_SUSPENDED      DR late fee receivable  / CR late fee suspense
--   INTEREST_TO_SUSPENSE    DR interest income      / CR interest suspense      (the loan goes into non-accrual)
--   INTEREST_FROM_SUSPENSE  DR interest suspense    / CR interest income        (paid while in non-accrual, cured, or closed)
--   LATE_FEE_TO_SUSPENSE    DR late fee income      / CR late fee suspense
--   LATE_FEE_FROM_SUSPENSE  DR late fee suspense    / CR late fee income
-- Example, a day of 3.23 interest on a loan that is not late: DR Interest receivable 3.23 / CR Interest income 3.23.
--
-- and a rule with code LND_WRITE_OFF, journal source CONSUMER_FINANCE, category LND_WRITE_OFF, all in journal 1, a debit and a credit line each:
--   PRINCIPAL_WRITTEN_OFF          DR loan loss provision (or write-off expense) / CR loans receivable
--   INTEREST_SUSPENSE_WRITTEN_OFF  DR interest suspense                          / CR interest receivable
--   INTEREST_WRITTEN_OFF           DR write-off expense                           / CR interest receivable  (taken to income before)
--   LATE_FEE_SUSPENSE_WRITTEN_OFF  DR late fee suspense                          / CR late fee receivable
--   LATE_FEE_WRITTEN_OFF           DR write-off expense                           / CR late fee receivable
--   CHARGES_WRITTEN_OFF            DR write-off expense                           / CR charges receivable
--   INSURANCE_WRITTEN_OFF          DR insurance payable (or write-off expense)    / CR the insurance account used on receipt
-- Example, 2,450 principal and 60 interest in suspense: DR Provision 2,450 / CR Loans receivable 2,450,
--   DR Interest suspense 60 / CR Interest receivable 60.
--
-- and a rule with code LND_RECOVERY, journal source CONSUMER_FINANCE, category LND_RECOVERY, all in journal 1 (money received on a written-off
-- loan; the loan stays written off):
--   DEBIT  account source "GL account of the bank account" BANK_RECEIPT_AMOUNT
--   DEBIT  customer credit balance (liability)             CREDIT_USED_AMOUNT
--   CREDIT recovery income (or the loan loss provision)    RECOVERY_AMOUNT      (up to what was written off and not yet recovered)
--   CREDIT customer credit balance (liability)             CREDIT_KEPT_AMOUNT   (anything beyond)
-- Example, 500 received on a loan written off at 2,560: DR Bank 500 / CR Recovery income 500.
-- =====================================================================================================================
DO $$
DECLARE
  v_apply  boolean := false;   -- false = preview only, true = change the data
  v_by     text    := 'SYSTEM';
  v_bl     record;
  v_line   text;
  v_source bigint;
  v_cat    record;
BEGIN
  -- 1. business lines of the GL
  FOREACH v_line IN ARRAY ARRAY['CONSUMER_FINANCE'] LOOP
    FOR v_bl IN SELECT s."COA_SEGMENT_ID", f.* FROM "GL_COA_SEGMENTS" s
                  JOIN "GL_COA_SEGMENT_VALUES" f ON f."COA_SEGMENT_ID" = s."COA_SEGMENT_ID" AND f."VALUE_CODE" = 'FACTORING'
                 WHERE s."SEGMENT_CODE" = 'BUSINESS_LINE'
                   AND NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" r WHERE r."COA_SEGMENT_ID" = s."COA_SEGMENT_ID" AND r."VALUE_CODE" = v_line)
    LOOP
      RAISE NOTICE 'Business line segment value % will be added (copy of FACTORING)', v_line;
      IF v_apply THEN
        INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID", "IS_SUMMARY",
                                             "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER", "REFERENCE_BUSINESS_LINE_CODE",
                                             "CREATED_BY", "CREATED_AT", "ROW_VERSION")
        VALUES (v_bl."COA_SEGMENT_ID", v_line,
                'Consumer Finance',
                'التمويل الاستهلاكي',
                'Consumer Finance', v_bl."PARENT_VALUE_ID", false, true, true, v_bl."EFFECTIVE_START_DATE", v_bl."SORT_ORDER" + 2, v_line, v_by, now(), 1);
      END IF;
    END LOOP;
  END LOOP;

  -- 2. journal source CONSUMER_FINANCE and category LND_DISBURSEMENT
  IF NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CONSUMER_FINANCE') THEN
    RAISE NOTICE 'Journal source CONSUMER_FINANCE will be added (copy of FACTORING)';
    IF v_apply THEN
      INSERT INTO "GL_JOURNAL_SOURCES" ("SOURCE_CODE", "SOURCE_NAME_EN", "SOURCE_NAME_AR", "SOURCE_GROUP_CODE", "DESCRIPTION", "IS_SYSTEM_SOURCE",
                                        "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED",
                                        "IS_DUPLICATE_CHECK", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
      SELECT 'CONSUMER_FINANCE', 'Consumer Finance', 'التمويل الاستهلاكي', "SOURCE_GROUP_CODE", 'Consumer finance postings', "IS_SYSTEM_SOURCE",
             "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED", "IS_DUPLICATE_CHECK", true,
             v_by, now(), 1
        FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'FACTORING';
    END IF;
  END IF;
  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CONSUMER_FINANCE';

  FOR v_cat IN SELECT * FROM (VALUES
      ('LND_DISBURSEMENT', 'Consumer Finance Disbursement', 'صرف التمويل', 'A retail loan paid out: loans receivable against the bank account, less the charges taken.'),
      ('LND_RECEIPT', 'Consumer Finance Receipt', 'تحصيل التمويل', 'A customer payment on a retail loan: the bank account or credit balance against each part paid.'),
      ('LND_EOD', 'Consumer Finance End of Day', 'إقفال اليوم للتمويل', 'Daily interest accrual, late fees, and moves into and out of suspense of retail loans.'),
      ('LND_WRITE_OFF', 'Consumer Finance Write-off', 'إعدام التمويل', 'A retail loan written off: principal, interest and late fees taken off the books.'),
      ('LND_RECOVERY', 'Consumer Finance Recovery', 'تحصيل تمويل مُعدم', 'Money received on a written-off retail loan.')) AS c(code, name_en, name_ar, descr)
  LOOP
    IF NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = v_cat.code) THEN
      RAISE NOTICE 'Journal category % will be added', v_cat.code;
      IF v_apply THEN
        IF v_source IS NULL THEN
          RAISE EXCEPTION 'Journal source FACTORING is missing, so CONSUMER_FINANCE could not be copied from it. Nothing changed.';
        END IF;
        INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                             "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                             "CREATED_BY", "CREATED_AT", "ROW_VERSION")
        VALUES (v_cat.code, v_cat.name_en, v_cat.name_ar, 'SOURCE_ACCOUNTING', v_source, false, false, true, true, v_cat.descr, v_by, now(), 1);
      END IF;
    END IF;
  END LOOP;

  IF NOT v_apply THEN
    RAISE NOTICE 'Preview only. Nothing was changed. Set v_apply := true and run again.';
  ELSE
    RAISE NOTICE 'Done. Now add the rules LND_DISBURSE, LND_RECEIPT, LND_EOD, LND_WRITE_OFF and LND_RECOVERY to each lending product (see the header).';
  END IF;
END $$;
