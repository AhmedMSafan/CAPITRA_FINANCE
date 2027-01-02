using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The legal case's stage facts (Ahmed, 17 Dec 2026, Preview 21): the judgment (date, result, amount awarded), the enforcement (start date,
    /// amount recovered so far) and the closing reason. Information only; nothing is posted.
    /// </summary>
    public partial class ColLegalStageFields : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(name: "JUDGMENT_DATE", table: "COL_LEGAL_CASES", type: "date", nullable: true);
            migrationBuilder.AddColumn<string>(name: "JUDGMENT_RESULT_CODE", table: "COL_LEGAL_CASES", type: "character varying(15)", maxLength: 15, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "AMOUNT_AWARDED", table: "COL_LEGAL_CASES", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "ENFORCEMENT_DATE", table: "COL_LEGAL_CASES", type: "date", nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "AMOUNT_RECOVERED", table: "COL_LEGAL_CASES", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<string>(name: "CLOSING_REASON_CODE", table: "COL_LEGAL_CASES", type: "character varying(15)", maxLength: 15, nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var c in new[] { "JUDGMENT_DATE", "JUDGMENT_RESULT_CODE", "AMOUNT_AWARDED", "ENFORCEMENT_DATE", "AMOUNT_RECOVERED", "CLOSING_REASON_CODE" })
                migrationBuilder.DropColumn(name: c, table: "COL_LEGAL_CASES");
        }
    }
}
