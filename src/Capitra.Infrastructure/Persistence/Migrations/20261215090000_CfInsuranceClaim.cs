using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Insurance as a claim (Ahmed, 15 Dec 2026): the premium Credit enters (LND_LOANS.INSURANCE_PREMIUM_AMOUNT) goes into the upfront
    /// claim (CLAIM_INSURANCE_AMOUNT); a claim payment keeps its insurance part (LND_CF_CLAIM_PAYMENTS.INSURANCE_AMOUNT), and rule
    /// CF_CLAIM_PAYMENT credits it to 230803 Insurance payable (INSURANCE_PAID_AMOUNT), on each consumer finance product's rule.
    /// </summary>
    public partial class CfInsuranceClaim : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "INSURANCE_PREMIUM_AMOUNT", table: "LND_LOANS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "CLAIM_INSURANCE_AMOUNT", table: "LND_LOANS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "INSURANCE_AMOUNT", table: "LND_CF_CLAIM_PAYMENTS", type: "numeric(18,2)", precision: 18, scale: 2,
                nullable: false, defaultValue: 0m);

            migrationBuilder.Sql("""
                INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                               "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                               "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT er."PRODUCT_EVENT_RULE_ID", NULL, 1, 25, 'C', 'INSURANCE_PAID_AMOUNT', 'ACCOUNT',
                       (SELECT ga."ACCOUNT_ID" FROM "GL_ACCOUNTS" ga WHERE ga."ACCOUNT_CODE" = '230803' AND ga."IS_ACTIVE" ORDER BY ga."ACCOUNT_ID" LIMIT 1),
                       'Insurance premium, owed to the insurer', true, 'MIGRATION', now(), 1
                  FROM "ADM_PRODUCT_EVENT_RULES" er
                 WHERE er."RULE_CODE" = 'CF_CLAIM_PAYMENT'
                   AND EXISTS (SELECT 1 FROM "GL_ACCOUNTS" ga WHERE ga."ACCOUNT_CODE" = '230803' AND ga."IS_ACTIVE")
                   AND EXISTS (SELECT 1 FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" x WHERE x."PRODUCT_EVENT_RULE_ID" = er."PRODUCT_EVENT_RULE_ID")
                   AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" x
                                    WHERE x."PRODUCT_EVENT_RULE_ID" = er."PRODUCT_EVENT_RULE_ID" AND x."AMOUNT_CODE" = 'INSURANCE_PAID_AMOUNT');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" WHERE "AMOUNT_CODE" = 'INSURANCE_PAID_AMOUNT';""");
            migrationBuilder.DropColumn(name: "INSURANCE_PREMIUM_AMOUNT", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "CLAIM_INSURANCE_AMOUNT", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "INSURANCE_AMOUNT", table: "LND_CF_CLAIM_PAYMENTS");
        }
    }
}
