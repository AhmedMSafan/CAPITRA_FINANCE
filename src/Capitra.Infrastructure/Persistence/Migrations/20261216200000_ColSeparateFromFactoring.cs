using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collection and the Cheques Wallet are separated from each other and from Factoring (agreed with Ahmed, 16 Dec 2026):
    /// <list type="bullet">
    /// <item>journal sources CHEQUE_WALLET "Cheques Wallet" and COLLECTION "Collection", copied from FACTORING (same approval and auto-post);</item>
    /// <item>product COLLECTION "Collection" (copied from CHEQUE_WALLET): the five collection rules (cheques collected, bank transfer received and
    /// reversed, returned cheque charge and its payment) and their actions move to it; CHEQUE_WALLET keeps the wallet rule only;</item>
    /// <item>the categories and rules post under their own source: CHW_RECEIVED under CHEQUE_WALLET; COL_COLLECTED, COL_BANK_TRANSFER and
    /// COL_CHQ_CHARGE under COLLECTION.</item>
    /// </list>
    /// A COLLECTION source already made by hand is kept; both sources post as FACTORING does (at once or waiting), so nothing changes in how
    /// these entries post. GL entries already posted keep their source. Nothing is done where the setup was never run.
    /// </summary>
    public partial class ColSeparateFromFactoring : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by      text := 'SYSTEM';
                  v_chw     bigint;
                  v_col     bigint;
                  v_wallet  bigint;
                  v_product bigint;
                BEGIN
                  INSERT INTO "GL_JOURNAL_SOURCES" ("SOURCE_CODE", "SOURCE_NAME_EN", "SOURCE_NAME_AR", "SOURCE_GROUP_CODE", "DESCRIPTION", "IS_SYSTEM_SOURCE",
                                                    "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED", "IS_REVERSAL_ALLOWED",
                                                    "IS_DUPLICATE_CHECK", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT s.code, s.en, s.ar, f."SOURCE_GROUP_CODE", s.descr, f."IS_SYSTEM_SOURCE", f."IS_MANUAL_ALLOWED", f."IS_IMPORT_ALLOWED",
                         f."IS_APPROVAL_REQUIRED", f."IS_AUTO_POST_ALLOWED", f."IS_REVERSAL_ALLOWED", f."IS_DUPLICATE_CHECK", true, v_by, now(), 1
                    FROM "GL_JOURNAL_SOURCES" f
                   CROSS JOIN (VALUES ('CHEQUE_WALLET', 'Cheques Wallet', 'محفظة الشيكات', 'Cheques Wallet: the clients'' cheques received in custody'),
                                      ('COLLECTION', 'Collection', 'التحصيل', 'Collection: cheques collected, bank transfers and returned cheque charges'))
                         AS s(code, en, ar, descr)
                   WHERE f."SOURCE_CODE" = 'FACTORING'
                     AND NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_SOURCES" x WHERE x."SOURCE_CODE" = s.code);
                  -- a COLLECTION source made earlier by hand is used as it is, but posts as the collection entries do today (as FACTORING)
                  UPDATE "GL_JOURNAL_SOURCES" t
                     SET "IS_APPROVAL_REQUIRED" = f."IS_APPROVAL_REQUIRED", "IS_AUTO_POST_ALLOWED" = f."IS_AUTO_POST_ALLOWED", "IS_ACTIVE" = true,
                         "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = t."ROW_VERSION" + 1
                    FROM "GL_JOURNAL_SOURCES" f
                   WHERE t."SOURCE_CODE" IN ('CHEQUE_WALLET', 'COLLECTION') AND f."SOURCE_CODE" = 'FACTORING'
                     AND (t."IS_APPROVAL_REQUIRED" IS DISTINCT FROM f."IS_APPROVAL_REQUIRED" OR t."IS_AUTO_POST_ALLOWED" IS DISTINCT FROM f."IS_AUTO_POST_ALLOWED"
                          OR NOT t."IS_ACTIVE");
                  SELECT "SOURCE_ID" INTO v_chw FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CHEQUE_WALLET';
                  SELECT "SOURCE_ID" INTO v_col FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'COLLECTION';

                  IF v_chw IS NOT NULL AND v_col IS NOT NULL THEN
                    UPDATE "GL_JOURNAL_CATEGORIES" SET "DEFAULT_SOURCE_ID" = CASE WHEN "CATEGORY_CODE" = 'CHW_RECEIVED' THEN v_chw ELSE v_col END,
                           "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "CATEGORY_CODE" IN ('CHW_RECEIVED', 'COL_COLLECTED', 'COL_BANK_TRANSFER', 'COL_CHQ_CHARGE');
                  ELSE
                    RAISE NOTICE 'No journal source FACTORING to copy: sources CHEQUE_WALLET and COLLECTION skipped (add them in GL setup).';
                  END IF;

                  SELECT "PRODUCT_ID" INTO v_wallet FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'CHEQUE_WALLET';
                  IF v_wallet IS NULL THEN
                    RAISE NOTICE 'No product CHEQUE_WALLET: product COLLECTION skipped.';
                    RETURN;
                  END IF;

                  INSERT INTO "ADM_PRODUCTS" ("PRODUCT_CODE", "PRODUCT_NAME_EN", "PRODUCT_NAME_AR", "BUSINESS_LINE_CODE", "PRODUCT_TYPE_CODE", "GL_TRAN_SET_CODE",
                                              "DEFAULT_CURRENCY_CODE", "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "IS_CORE_MODULE", "MPP_PV_RATE", "MPP_LATE_FEE_RATE",
                                              "MPP_RESERVED_AMOUNT_PCT", "MPP_INVESTOR_PAYMENT_PCT", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT 'COLLECTION', 'Collection', 'التحصيل', "BUSINESS_LINE_CODE", 'COLLECTION', 'COL', "DEFAULT_CURRENCY_CODE", "EFFECTIVE_FROM_DATE",
                         true, true, 0, 0, 0, 0, v_by, now(), 1
                    FROM "ADM_PRODUCTS" WHERE "PRODUCT_ID" = v_wallet
                     AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'COLLECTION');
                  SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'COLLECTION';

                  -- the collection rules and actions move to COLLECTION; every rule of the two posts under its own source
                  UPDATE "ADM_PRODUCT_EVENT_RULES" SET "PRODUCT_ID" = v_product, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                   WHERE "PRODUCT_ID" = v_wallet AND "RULE_CODE" <> 'CHW_CHEQUES_RECEIVED';
                  UPDATE "ADM_PRODUCT_ACTIONS" SET "PRODUCT_ID" = v_product, "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                   WHERE "PRODUCT_ID" = v_wallet AND "ACTION_CODE" <> 'CHW_BATCH_SUBMIT';
                  IF v_chw IS NOT NULL AND v_col IS NOT NULL THEN
                    UPDATE "ADM_PRODUCT_EVENT_RULES" SET "JOURNAL_SOURCE_ID" = CASE WHEN "PRODUCT_ID" = v_wallet THEN v_chw ELSE v_col END,
                           "UPDATED_BY" = v_by, "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                     WHERE "PRODUCT_ID" IN (v_wallet, v_product);
                  END IF;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
