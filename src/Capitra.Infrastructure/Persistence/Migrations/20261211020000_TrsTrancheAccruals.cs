using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Treasury daily interest (agreed with Ahmed, 11 Dec 2026): TRS_TRANCHE_ACCRUALS keeps each tranche's interest of each day, and the
    /// journal category TRS_INTEREST (source TREASURY) carries the night batch entry Dr interest expense / Cr accrued interest payable.
    /// </summary>
    public partial class TrsTrancheAccruals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TRS_TRANCHE_ACCRUALS",
                columns: table => new
                {
                    ACCRUAL_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TRANCHE_ID = table.Column<long>(type: "bigint", nullable: false),
                    ACCRUAL_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    OUTSTANDING_AMOUNT = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    RATE_PCT = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    DAY_BASIS_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    INTEREST_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRS_TRANCHE_ACCRUALS", x => x.ACCRUAL_ID);
                    table.ForeignKey(
                        name: "FK_TRS_TRANCHE_ACCRUALS_TRS_FACILITY_TRANCHES",
                        column: x => x.TRANCHE_ID,
                        principalTable: "TRS_FACILITY_TRANCHES",
                        principalColumn: "TRANCHE_ID",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "UQ_TRS_TRANCHE_ACCRUALS_TRANCHE_ID_ACCRUAL_DATE", table: "TRS_TRANCHE_ACCRUALS",
                columns: ["TRANCHE_ID", "ACCRUAL_DATE"], unique: true);

            migrationBuilder.Sql("""
                INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                     "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                     "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 'TRS_INTEREST', 'Treasury Interest Accrual', 'استحقاق فوائد البنوك', 'SOURCE_ACCOUNTING', s."SOURCE_ID", false, false, true, true,
                       'Daily interest of bank tranches: Dr interest expense / Cr accrued interest payable.', 'SYSTEM', now(), 1
                  FROM "GL_JOURNAL_SOURCES" s
                 WHERE s."SOURCE_CODE" = 'TREASURY'
                   AND NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'TRS_INTEREST');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TRS_TRANCHE_ACCRUALS");
        }
    }
}
