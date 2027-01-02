using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Products by Business Line (Ahmed, 14 Dec 2026): IS_CORE_MODULE on ADM_PRODUCTS (Cheques Wallet and Treasury Funding are core
    /// modules, kept for their GL rules and not shown as products); the Leasing line (inactive, no products); the Screening line shown as
    /// Risk & Compliance Services, its product named Screening, and the products AML and Fraud Detection (inactive until built), each with
    /// its GL transaction set counter.
    /// </summary>
    public partial class AdmProductsByLine : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IS_CORE_MODULE",
                table: "ADM_PRODUCTS",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE "ADM_PRODUCTS" SET "IS_CORE_MODULE" = true WHERE "PRODUCT_CODE" IN ('CHEQUE_WALLET', 'TREASURY_FUNDING');

                INSERT INTO "ADM_LKP_BUSINESS_LINES" ("CODE", "NAME_EN", "NAME_AR", "DESCRIPTION", "DISPLAY_ORDER", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'LEASING', 'Leasing', 'التأجير التمويلي', 'Financial leasing.', 60, false, 'MIGRATION', now(), 1
                 WHERE NOT EXISTS (SELECT 1 FROM "ADM_LKP_BUSINESS_LINES" WHERE "CODE" = 'LEASING');

                UPDATE "ADM_LKP_BUSINESS_LINES" SET "NAME_EN" = 'Risk & Compliance Services', "NAME_AR" = 'خدمات المخاطر والالتزام',
                       "UPDATED_BY" = 'MIGRATION', "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                 WHERE "CODE" = 'SCREENING';
                UPDATE "ADM_PRODUCTS" SET "PRODUCT_NAME_EN" = 'Screening', "UPDATED_BY" = 'MIGRATION', "UPDATED_AT" = now(), "ROW_VERSION" = "ROW_VERSION" + 1
                 WHERE "PRODUCT_CODE" = 'SCR_SERVICES';

                INSERT INTO "ADM_PRODUCTS" ("PRODUCT_CODE", "PRODUCT_NAME_EN", "PRODUCT_NAME_AR", "BUSINESS_LINE_CODE", "PRODUCT_TYPE_CODE", "GL_TRAN_SET_CODE",
                                            "DEFAULT_CURRENCY_CODE", "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "IS_CORE_MODULE", "MPP_PV_RATE", "MPP_LATE_FEE_RATE",
                                            "MPP_RESERVED_AMOUNT_PCT", "MPP_INVESTOR_PAYMENT_PCT", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT p.code, p.en, p.ar, 'SCREENING', 'SERVICE', p.ts,
                       (SELECT "CURRENCY_CODE" FROM "ADM_LKP_CURRENCIES" WHERE "CURRENCY_CODE" = 'EGP'), DATE '2026-12-14', false, false, 0, 0, 0, 0, 'MIGRATION', now(), 1
                  FROM (VALUES ('AML', 'AML', 'مكافحة غسل الأموال', 'AML'), ('FRAUD_DETECTION', 'Fraud Detection', 'كشف الاحتيال', 'FRD')) AS p(code, en, ar, ts)
                 WHERE EXISTS (SELECT 1 FROM "ADM_LKP_BUSINESS_LINES" WHERE "CODE" = 'SCREENING')
                   AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCTS" x WHERE x."PRODUCT_CODE" = p.code OR x."GL_TRAN_SET_CODE" = p.ts)
                   AND NOT EXISTS (SELECT 1 FROM "GL_TRAN_SET_SEQUENCES" s WHERE s."MODULE_CODE" = p.ts);

                INSERT INTO "GL_TRAN_SET_SEQUENCES" ("MODULE_CODE", "YEAR_NO", "APP_CODE", "MODULE_NAME_EN", "MODULE_NAME_AR", "LAST_NO", "DIGITS", "IS_ACTIVE",
                                                     "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT p."GL_TRAN_SET_CODE", extract(year FROM now())::int, 'SCREENING', p."PRODUCT_NAME_EN", p."PRODUCT_NAME_AR", 0, 8, true, 'MIGRATION', now(), 1
                  FROM "ADM_PRODUCTS" p
                 WHERE p."PRODUCT_CODE" IN ('AML', 'FRAUD_DETECTION')
                   AND NOT EXISTS (SELECT 1 FROM "GL_TRAN_SET_SEQUENCES" s WHERE s."MODULE_CODE" = p."GL_TRAN_SET_CODE");
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "IS_CORE_MODULE", table: "ADM_PRODUCTS");
        }
    }
}
