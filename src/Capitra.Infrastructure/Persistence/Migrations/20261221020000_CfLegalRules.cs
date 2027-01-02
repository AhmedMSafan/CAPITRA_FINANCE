using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Early payment and what can be financed (Ahmed, 21 Dec 2026, Preview 61, A1-A3): the customer's written notice to pay early on the finance,
    /// and the new CF line parameters with their defaults approved, so lending goes on as before: early payment from instalment 2 after 30 days'
    /// notice, at most 2% fee; a term of at least 6 months; no gold or precious metals.
    /// </summary>
    public partial class CfLegalRules : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(name: "EARLY_PAY_NOTICE_DATE", table: "LND_LOANS", type: "date", nullable: true);

            migrationBuilder.Sql("""
                INSERT INTO "LND_PARAMETER_VALUES" ("PARAMETER_CODE", "SCOPE_CODE", "VALUE_TEXT", "EFFECTIVE_FROM_DATE", "DECISION_REFERENCE", "REQUEST_REASON",
                    "STATUS_CODE", "REQUESTED_BY", "REQUESTED_AT", "DECIDED_BY", "DECIDED_AT", "DECISION_NOTES", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.code, 'CF', v.val, DATE '2026-01-01', v.ref, 'Default (Ahmed, 21 Dec 2026)', 'APPROVED', 'SYSTEM', now(), 'SYSTEM', now(),
                       'Default, to be confirmed by compliance', 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('LND.EARLY_PAY_CHECK', 'true', 'Law 18/2020 Art 10.6; Decree 869/2021 Cl 10'),
                    ('LND.EARLY_PAY_FROM_INSTALMENT', '2', 'Decree 869/2021 Cl 10'),
                    ('LND.EARLY_PAY_NOTICE_DAYS', '30', 'Decree 869/2021 Cl 10'),
                    ('LND.EARLY_PAY_MAX_FEE_PCT', '2', 'Decree 869/2021 Cl 10'),
                    ('LND.MIN_TERM_CHECK', 'true', 'Law 18/2020 Art 1.3'),
                    ('LND.MIN_TERM_MONTHS', '6', 'Law 18/2020 Art 1.3'),
                    ('LND.BANNED_GOODS_CHECK', 'true', 'Decree 83/2021'),
                    ('LND.BANNED_GOODS', 'gold, silver, platinum, precious metals, bullion, ذهب, فضة, بلاتين, سبائك', 'Decree 83/2021; FRA circular Sep 2026')
                  ) v(code, val, ref)
                 WHERE NOT EXISTS (SELECT 1 FROM "LND_PARAMETER_VALUES" x WHERE x."PARAMETER_CODE" = v.code AND x."SCOPE_CODE" = 'CF');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "EARLY_PAY_NOTICE_DATE", table: "LND_LOANS");
            migrationBuilder.Sql("""
                DELETE FROM "LND_PARAMETER_VALUES" WHERE "REQUESTED_BY" = 'SYSTEM' AND "PARAMETER_CODE" IN ('LND.EARLY_PAY_CHECK', 'LND.EARLY_PAY_FROM_INSTALMENT',
                    'LND.EARLY_PAY_NOTICE_DAYS', 'LND.EARLY_PAY_MAX_FEE_PCT', 'LND.MIN_TERM_CHECK', 'LND.MIN_TERM_MONTHS', 'LND.BANNED_GOODS_CHECK', 'LND.BANNED_GOODS');
                """);
        }
    }
}
