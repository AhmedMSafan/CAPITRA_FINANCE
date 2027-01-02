using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Bank limits by business line (agreed with Ahmed, 19 Dec 2026): TRS_CREDIT_FACILITIES.PAYMENT_ACCOUNT_ID (the account a limit pays from,
    /// filled from its first received tranche), TRS_LIMIT_USAGES (what each payment took from a limit, per tranche and business line), and the
    /// rules' Warn action becomes Needs approval (two choices: Block or Needs approval).
    /// </summary>
    public partial class TrsLimitRules : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "PAYMENT_ACCOUNT_ID",
                table: "TRS_CREDIT_FACILITIES",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TRS_LIMIT_USAGES",
                columns: table => new
                {
                    USAGE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FACILITY_ID = table.Column<long>(type: "bigint", nullable: false),
                    TRANCHE_ID = table.Column<long>(type: "bigint", nullable: false),
                    BUSINESS_LINE_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    USAGE_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: true),
                    DISBURSEMENT_ID = table.Column<long>(type: "bigint", nullable: true),
                    REFERENCE = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRS_LIMIT_USAGES", x => x.USAGE_ID);
                });

            migrationBuilder.CreateIndex(name: "IX_TRS_LIMIT_USAGES_DISBURSEMENT_ID", table: "TRS_LIMIT_USAGES", column: "DISBURSEMENT_ID");
            migrationBuilder.CreateIndex(name: "IX_TRS_LIMIT_USAGES_FACILITY_ID", table: "TRS_LIMIT_USAGES", column: "FACILITY_ID");
            migrationBuilder.CreateIndex(name: "IX_TRS_LIMIT_USAGES_LOAN_ID", table: "TRS_LIMIT_USAGES", column: "LOAN_ID");
            migrationBuilder.CreateIndex(name: "IX_TRS_LIMIT_USAGES_TRANCHE_ID", table: "TRS_LIMIT_USAGES", column: "TRANCHE_ID");

            migrationBuilder.Sql("""
                UPDATE "TRS_CREDIT_FACILITIES" f SET "PAYMENT_ACCOUNT_ID" = (
                    SELECT t."ACCOUNT_ID" FROM "TRS_FACILITY_TRANCHES" t
                    WHERE t."FACILITY_ID" = f."FACILITY_ID" AND t."ACCOUNT_ID" IS NOT NULL
                    ORDER BY t."RELEASED_DATE" NULLS LAST, t."TRANCHE_ID" LIMIT 1)
                WHERE f."PAYMENT_ACCOUNT_ID" IS NULL;
                UPDATE "TRS_BANK_RULES" SET "BREACH_ACTION_CODE" = 'OVERRIDE' WHERE "BREACH_ACTION_CODE" = 'WARN';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TRS_LIMIT_USAGES");
            migrationBuilder.DropColumn(name: "PAYMENT_ACCOUNT_ID", table: "TRS_CREDIT_FACILITIES");
        }
    }
}
