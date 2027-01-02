-- =====================================================================================================================
-- Refund to the customer (Ahmed, 25 Dec 2026): Collection › Pay Customer Dues › Refund to the customer.
-- The customer's money not used yet sits in 230104 Customer Unallocated Receipts (a liability: we owe it to the customer). A refund pays it
-- back to the customer's bank account from one of our current accounts:
--   journal category COL_REFUND "Customer refunds", and rule COL_CUSTOMER_REFUND of product COLLECTION (source COLLECTION), linked to its action:
--     DR 230104 Customer Unallocated Receipts      REFUND_AMOUNT   (we owe the customer less)
--     CR our bank account (BANK_ACCOUNT line)      REFUND_AMOUNT   (the account chosen on the screen: its GL account from Treasury)
-- Safe to run again: a rule that exists is left as it is.
-- =====================================================================================================================
DO $$
DECLARE
  v_by       text := 'SETUP';
  v_from     date := DATE '2020-01-01';
  v_receipts bigint;
  v_source   bigint;
  v_cat      bigint;
  v_product  bigint;
  v_rule     bigint;
BEGIN
  SELECT "ACCOUNT_ID" INTO v_receipts FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '230104' ORDER BY "ACCOUNT_ID" LIMIT 1;
  SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'COLLECTION';
  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'COLLECTION';
  IF v_receipts IS NULL THEN
    RAISE EXCEPTION 'GL account 230104 Customer Unallocated Receipts was not found. Nothing changed.';
  END IF;
  IF v_product IS NULL OR v_source IS NULL THEN
    RAISE EXCEPTION 'Product COLLECTION or journal source COLLECTION is missing. Run setup-returned-cheque-charge.sql first. Nothing changed.';
  END IF;

  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  SELECT 'COL_REFUND', 'Customer refunds', 'رد مبالغ للعملاء', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
         'The customer''s money not used, paid back to their bank account.', v_by, now(), 1
   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_REFUND');
  SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_REFUND';

  SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES" WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'COL_CUSTOMER_REFUND';
  IF v_rule IS NOT NULL THEN
    RAISE NOTICE 'rule COL_CUSTOMER_REFUND exists (id %): its GL entries are left as they are', v_rule;
  ELSE
    INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR", "PRIORITY_NO",
                                           "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_product, v_source, v_cat, 'COL_CUSTOMER_REFUND', 'Customer refund', 'رد مبالغ للعميل', 7, v_from, true, v_by, now(), 1)
    RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
    VALUES (v_rule, NULL, 1, 10, 'D', 'REFUND_AMOUNT', 'ACCOUNT', v_receipts, 'Refunded to the customer', true, v_by, now(), 1),
           (v_rule, NULL, 1, 20, 'C', 'REFUND_AMOUNT', 'BANK_ACCOUNT', NULL, 'Paid out of our bank account', true, v_by, now(), 1);
    RAISE NOTICE 'rule COL_CUSTOMER_REFUND created (id %)', v_rule;
  END IF;
  INSERT INTO "ADM_PRODUCT_ACTIONS" ("PRODUCT_ID", "ACTION_CODE", "PRODUCT_EVENT_RULE_ID", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
  VALUES (v_product, 'COL_CUSTOMER_REFUND', v_rule, true, v_by, now(), 1)
  ON CONFLICT ("ACTION_CODE") DO NOTHING;
END $$;

-- what was set up
SELECT r."RULE_CODE", l."LINE_NO", l."DEBIT_CREDIT_CODE", l."ACCOUNT_SOURCE_CODE", a."ACCOUNT_CODE", a."ACCOUNT_NAME_EN", l."AMOUNT_CODE"
  FROM "ADM_PRODUCT_EVENT_RULES" r
  LEFT JOIN "ADM_PRODUCT_EVENT_RULE_GL_LINES" l ON l."PRODUCT_EVENT_RULE_ID" = r."PRODUCT_EVENT_RULE_ID"
  LEFT JOIN "GL_ACCOUNTS" a ON a."ACCOUNT_ID" = l."ACCOUNT_ID"
 WHERE r."RULE_CODE" = 'COL_CUSTOMER_REFUND'
 ORDER BY l."JOURNAL_NO", l."LINE_NO";
