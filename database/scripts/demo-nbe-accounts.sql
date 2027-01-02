-- =====================================================================================================================
-- Capitra demo: our three current accounts at NBE (agreed with Ahmed, 13 Dec 2026). Demo numbers in NBE's format, not real accounts:
--   account number 17 digits, IBAN EG + 2 check digits + bank 0003 + branch 0001 + account (29 characters, valid check digits).
--   1. 10010000245110010  Receives tranches; pays suppliers                                   (was 42424324324, renumbered)
--   2. 10010000245120010  Customer collections: transfers, cheques, fees; later pays the bank loan
--   3. 10010000245130010  Our capital at NBE, used for self-funded finance
-- All three post to GL 110102 Current Account at NBE - EGP; each keeps its own balance.
-- Run in pgAdmin > Query Tool on CAPITRA_DB after the app has started once. Press F5. Safe to run again: nothing is duplicated and
-- balances are not touched (reset-all-portfolios.sql sets them to 0 and keeps the accounts). One block: any error changes nothing.
-- =====================================================================================================================
DO $$
DECLARE
  v_by   text := 'SETUP';
  v_bank "TRS_BANKS"%ROWTYPE;
  r      record;
BEGIN
  SELECT * INTO v_bank FROM "TRS_BANKS" WHERE "BANK_CODE" = 'NBE';
  IF v_bank."BANK_ID" IS NULL THEN
    RAISE EXCEPTION 'Bank NBE was not found in Treasury > Banks. Nothing changed.';
  END IF;

  -- the old demo account becomes account 1
  UPDATE "TRS_BANK_ACCOUNTS"
     SET "ACCOUNT_NO" = '10010000245110010', "ACCOUNT_REF" = 'NBE-10010000245110010', "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
   WHERE "BANK_ID" = v_bank."BANK_ID" AND "ACCOUNT_NO" = '42424324324'
     AND NOT EXISTS (SELECT 1 FROM "TRS_BANK_ACCOUNTS" WHERE "BANK_ID" = v_bank."BANK_ID" AND "ACCOUNT_NO" = '10010000245110010');

  FOR r IN SELECT * FROM (VALUES
      ('10010000245110010', 'EG960003000110010000245110010', 'Receives tranches; pays suppliers',
       'تستلم الشرائح البنكية؛ تسدد للموردين'),
      ('10010000245120010', 'EG470003000110010000245120010', 'Customer collections: transfers, cheques, fees; later pays the bank loan',
       'تحصيلات العملاء: التحويلات والشيكات والرسوم؛ تسدد القرض البنكي لاحقًا'),
      ('10010000245130010', 'EG950003000110010000245130010', 'Our capital at NBE, used for self-funded finance',
       'رأس مالنا لدى البنك الأهلي، للتمويل من مواردنا الذاتية')
    ) AS x(no, iban, en, ar)
  LOOP
    INSERT INTO "TRS_BANK_ACCOUNTS" ("COMPANY_ID", "BANK_ID", "ACCOUNT_REF", "ACCOUNT_NO", "IBAN", "CURRENCY_CODE", "ACCOUNT_TYPE_CODE", "PURPOSE_EN",
                                     "PURPOSE_AR", "OPENING_DATE", "ERP_ACCOUNT_CODE", "CURRENT_BALANCE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    SELECT v_bank."COMPANY_ID", v_bank."BANK_ID", 'NBE-' || r.no, r.no, r.iban, 'EGP', 'CURRENT', r.en, r.ar, DATE '2026-01-01', '110102', 0, true, v_by, now(), 1
     WHERE NOT EXISTS (SELECT 1 FROM "TRS_BANK_ACCOUNTS" WHERE "BANK_ID" = v_bank."BANK_ID" AND "ACCOUNT_NO" = r.no);

    UPDATE "TRS_BANK_ACCOUNTS"
       SET "IBAN" = r.iban, "PURPOSE_EN" = r.en, "PURPOSE_AR" = r.ar, "ERP_ACCOUNT_CODE" = '110102', "CURRENCY_CODE" = 'EGP', "IS_ACTIVE" = true,
           "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
     WHERE "BANK_ID" = v_bank."BANK_ID" AND "ACCOUNT_NO" = r.no;
  END LOOP;
END $$;

SELECT a."ACCOUNT_ID", a."ACCOUNT_NO", a."IBAN", a."PURPOSE_EN", a."ERP_ACCOUNT_CODE" AS gl_account, a."CURRENT_BALANCE", a."IS_ACTIVE"
  FROM "TRS_BANK_ACCOUNTS" a JOIN "TRS_BANKS" k ON k."BANK_ID" = a."BANK_ID"
 WHERE k."BANK_CODE" = 'NBE'
 ORDER BY a."ACCOUNT_NO";
