-- Collections test data (Ahmed, 16 Dec 2026): 8 ACTIVE consumer finances numbered SIM-..., for CRM customer 2, with dues and past dues,
-- so the Collections Worklist can be tried. DATA ONLY: no GL entries, no disbursement, no workflow. Cleared by reset-all-portfolios.sql.
--
--   SIM-01  next instalment due in 1 day       (Due soon)
--   SIM-02  next instalment due in 3 days      (Due soon)
--   SIM-03  10 days late                       (1-30)
--   SIM-04  25 days late                       (1-30)
--   SIM-05  45 days late, 2 bills              (31-60)
--   SIM-06  75 days late, 3 bills              (61-90)
--   SIM-07  120 days late, 4 bills             (90+)
--   SIM-08  up to date, next due in 20 days    (not shown)
--
-- Each finance: 12,000 at 24% flat for 12 months = 12 monthly instalments of 1,240 (1,000 principal + 240 interest). Instalments due
-- before the "late since" day are PAID, the rest are DUE. Product CONSUMER_GOODS_FINANCE (licence CF); the day count, late fee, payment
-- order, prepayment and early settlement settings are copied from its latest APPROVED version in effect (17 Dec 2026: no finance needs to
-- exist first, so it works right after a reset). Run it again to replace the SIM finances.
DO $$
DECLARE
  v_client   bigint := 2;
  v_today    date;
  v_tpl      "LND_PRODUCT_VERSIONS"%ROWTYPE;
  v_loan     bigint;
  v_first    date;
  v_due      date;
  v_paid     boolean;
  v_no       int;
  -- number, goods, supplier, the day an instalment falls on (relative to today), how many unpaid instalments are already due on it
  r          record;
BEGIN
  IF NOT EXISTS (SELECT 1 FROM "CRM_CLIENTS" WHERE "CLIENT_ID" = v_client) THEN
    RAISE EXCEPTION 'CRM customer % not found.', v_client;
  END IF;
  -- the business date: the open day, else the day after the last one closed, else today
  SELECT COALESCE((SELECT MIN("BUSINESS_DATE") FROM "EOD_DAYS" WHERE "STATUS_CODE" = 'OPEN'),
                  (SELECT MAX("BUSINESS_DATE") + 1 FROM "EOD_DAYS"), current_date) INTO v_today;

  -- the product's version in effect
  SELECT v.* INTO v_tpl
    FROM "LND_PRODUCT_VERSIONS" v JOIN "ADM_PRODUCTS" p ON p."PRODUCT_ID" = v."PRODUCT_ID"
   WHERE p."PRODUCT_CODE" = 'CONSUMER_GOODS_FINANCE' AND v."STATUS_CODE" = 'APPROVED' AND v."EFFECTIVE_FROM_DATE" <= v_today
   ORDER BY v."EFFECTIVE_FROM_DATE" DESC, v."VERSION_NO" DESC LIMIT 1;
  IF v_tpl."PRODUCT_VERSION_ID" IS NULL THEN
    RAISE EXCEPTION 'Product CONSUMER_GOODS_FINANCE has no APPROVED version in effect on %. Approve one in Admin first.', v_today;
  END IF;

  -- remove an earlier run
  -- Phase 2 records of the SIM finances
  DELETE FROM "COL_LEGAL_FEE_PAYMENTS" WHERE "FEE_ID" IN (SELECT "FEE_ID" FROM "COL_LEGAL_FEES" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%'));
  DELETE FROM "COL_LEGAL_FEES" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%');
  DELETE FROM "COL_LEGAL_HEARINGS" WHERE "LEGAL_CASE_ID" IN (SELECT "LEGAL_CASE_ID" FROM "COL_LEGAL_CASES" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%'));
  DELETE FROM "COL_LEGAL_CASES" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%');
  DELETE FROM "COL_SETTLEMENTS" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%');
  DELETE FROM "COL_COLLECTION_CONTACTS" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%');
  DELETE FROM "COL_PAY_PROMISES" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%');
  DELETE FROM "COL_COLLECTION_CASES" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%');
  DELETE FROM "LND_INSTALLMENTS" WHERE "LOAN_ID" IN (SELECT "LOAN_ID" FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%');
  DELETE FROM "LND_LOANS" WHERE "LOAN_NUMBER" LIKE 'SIM-%';

  FOR r IN SELECT * FROM (VALUES
      ('SIM-01', 'Samsung TV 55',      'B.TECH',   1,   0),
      ('SIM-02', 'Washing machine',    'Raya',     3,   0),
      ('SIM-03', 'Laptop',             'B.TECH',  -10,  1),
      ('SIM-04', 'Refrigerator',       'Elaraby', -25,  1),
      ('SIM-05', 'Air conditioner',    'Elaraby', -45,  2),
      ('SIM-06', 'Mobile phone',       'Raya',    -75,  3),
      ('SIM-07', 'Furniture set',      'Hub',    -120,  4),
      ('SIM-08', 'Microwave',          'B.TECH',  20,   0)
    ) AS t(num, goods, supplier, offset_days, late_bills)
  LOOP
    -- the first unpaid instalment falls on today + offset; 2 instalments were paid before the first unpaid one
    -- (SIM-05 to SIM-07: the next ones a month apart are also past due, giving 2, 3 and 4 late bills; SIM-08: due in 20 days)
    v_first := ((v_today + r.offset_days) - make_interval(months => 2))::date;

    INSERT INTO "LND_LOANS" ("LOAN_NUMBER", "CLIENT_ID", "PRODUCT_ID", "PRODUCT_VERSION_ID", "LICENCE_CODE", "STATUS_CODE",
        "CURRENCY_CODE", "PRINCIPAL_AMOUNT", "ANNUAL_RATE_PCT", "RATE_MARGIN_PCT", "INTEREST_METHOD_CODE", "DAY_COUNT_CODE",
        "REPAYMENT_FREQUENCY_CODE", "TERM_MONTHS", "INSTALLMENT_COUNT", "INSTALLMENT_AMOUNT", "TOTAL_INTEREST_AMOUNT",
        "DISBURSEMENT_DATE", "FIRST_DUE_DATE", "MATURITY_DATE", "DAYS_LATE", "INTEREST_SUSPENSE_AMOUNT", "LATE_FEE_SUSPENSE_AMOUNT",
        "IS_NON_ACCRUAL", "IS_WRITE_OFF_PROPOSED", "IS_INSURANCE_REQUIRED", "IS_PREPAYMENT_ALLOWED", "EARLY_SETTLEMENT_FEE_PCT",
        "PREPAYMENT_FEE_PCT", "PREPAYMENT_RECALC_CODE", "PAYMENT_ORDER", "LATE_FEE_TYPE_CODE", "LATE_FEE_BASE_CODE", "LATE_FEE_GRACE_DAYS",
        "LATE_FEE_RATE_PCT", "LATE_FEE_FLAT_AMOUNT", "HOLIDAY_RULE_CODE", "GOODS_DESCRIPTION", "MERCHANT_NAME",
        "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (r.num, v_client, v_tpl."PRODUCT_ID", v_tpl."PRODUCT_VERSION_ID", 'CF', 'ACTIVE',
        'EGP', 12000, 24, 0, 'FLAT', v_tpl."DAY_COUNT_CODE",
        'MONTHLY', 12, 12, 1240, 2880,
        (v_first - interval '1 month')::date, v_first, (v_first + interval '11 months')::date,
        GREATEST(-r.offset_days, 0), 0, 0,
        false, false, false, v_tpl."IS_PREPAYMENT_ALLOWED", v_tpl."EARLY_SETTLEMENT_FEE_PCT",
        v_tpl."PREPAYMENT_FEE_PCT", v_tpl."PREPAYMENT_RECALC_CODE", v_tpl."PAYMENT_ORDER", v_tpl."LATE_FEE_TYPE_CODE", v_tpl."LATE_FEE_BASE_CODE",
        v_tpl."LATE_FEE_GRACE_DAYS", v_tpl."LATE_FEE_RATE_PCT", v_tpl."LATE_FEE_FLAT_AMOUNT", 'MODIFIED_FORWARD', r.goods, r.supplier,
        'SIMULATION', now(), 1)
    RETURNING "LOAN_ID" INTO v_loan;

    FOR v_no IN 1..12 LOOP
      v_due := (v_first + make_interval(months => v_no - 1))::date;
      -- instalments 1 and 2 are paid; from the 3rd on (the one on today + offset) they are unpaid
      v_paid := v_no <= 2;
      INSERT INTO "LND_INSTALLMENTS" ("LOAN_ID", "INSTALLMENT_NO", "DUE_DATE", "INTEREST_DATE", "STATUS_CODE",
          "OPENING_PRINCIPAL_AMOUNT", "CLOSING_PRINCIPAL_AMOUNT", "PRINCIPAL_DUE_AMOUNT", "PRINCIPAL_PAID_AMOUNT",
          "INTEREST_DUE_AMOUNT", "INTEREST_PAID_AMOUNT", "INTEREST_ACCRUED_AMOUNT", "CHARGES_DUE_AMOUNT", "CHARGES_PAID_AMOUNT",
          "INSURANCE_DUE_AMOUNT", "INSURANCE_PAID_AMOUNT", "LATE_FEE_DUE_AMOUNT", "LATE_FEE_PAID_AMOUNT", "LATE_FEE_DAYS",
          "CREATED_BY", "CREATED_AT", "ROW_VERSION")
      VALUES (v_loan, v_no, v_due, v_due, CASE WHEN v_paid THEN 'PAID' ELSE 'DUE' END,
          12000 - (v_no - 1) * 1000, 12000 - v_no * 1000, 1000, CASE WHEN v_paid THEN 1000 ELSE 0 END,
          240, CASE WHEN v_paid THEN 240 ELSE 0 END, CASE WHEN v_due <= v_today THEN 240 ELSE 0 END, 0, 0,
          0, 0, 0, 0, 0,
          'SIMULATION', now(), 1);
    END LOOP;
  END LOOP;
  RAISE NOTICE 'Business date %: 8 SIM finances created for customer %.', v_today, v_client;
END $$;

-- what was made: each SIM finance, its days late and its next unpaid instalment
SELECT l."LOAN_NUMBER", l."GOODS_DESCRIPTION", l."DAYS_LATE",
       MIN(i."DUE_DATE") FILTER (WHERE i."STATUS_CODE" <> 'PAID') AS "NEXT_UNPAID_DUE"
  FROM "LND_LOANS" l JOIN "LND_INSTALLMENTS" i ON i."LOAN_ID" = l."LOAN_ID"
 WHERE l."LOAN_NUMBER" LIKE 'SIM-%'
 GROUP BY l."LOAN_NUMBER", l."GOODS_DESCRIPTION", l."DAYS_LATE"
 ORDER BY l."LOAN_NUMBER";
