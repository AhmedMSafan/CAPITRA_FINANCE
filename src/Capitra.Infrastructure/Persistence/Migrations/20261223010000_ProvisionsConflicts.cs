using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Provisioning, the write-off conditions and the maker-checker conflicts report (Ahmed, 23 Dec 2026): LND_PROVISION_RUNS and LND_PROVISIONS,
    /// LND_LOANS.PROVISION_AMOUNT; on LND_WRITE_OFFS the board resolution, the credit department memo and the provision used; WFE_APPROVAL_SKIPS
    /// (actions done alone while their approval type is off); and the CF line parameters, approved defaults.
    /// </summary>
    public partial class ProvisionsConflicts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "PROVISION_AMOUNT", table: "LND_LOANS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<string>(name: "BOARD_RESOLUTION_NO", table: "LND_WRITE_OFFS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "BOARD_RESOLUTION_DATE", table: "LND_WRITE_OFFS", type: "date", nullable: true);
            migrationBuilder.AddColumn<long>(name: "BOARD_DOCUMENT_ID", table: "LND_WRITE_OFFS", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CREDIT_MEMO", table: "LND_WRITE_OFFS", type: "character varying(4000)", maxLength: 4000, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "PROVISION_AMOUNT", table: "LND_WRITE_OFFS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "LND_PROVISION_RUNS",
                columns: table => new
                {
                    PROVISION_RUN_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RUN_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    IS_MONTH_END = table.Column<bool>(type: "boolean", nullable: false),
                    LOANS_COUNT = table.Column<int>(type: "integer", nullable: false),
                    PROVISION_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CHARGED_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RELEASED_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IS_GL_POSTED = table.Column<bool>(type: "boolean", nullable: false),
                    GL_TRAN_SET_IDS = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_LND_PROVISION_RUNS", x => x.PROVISION_RUN_ID));
            migrationBuilder.CreateIndex(name: "UQ_LND_PROVISION_RUNS_RUN_DATE", table: "LND_PROVISION_RUNS", column: "RUN_DATE", unique: true);

            migrationBuilder.CreateTable(
                name: "LND_PROVISIONS",
                columns: table => new
                {
                    PROVISION_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PROVISION_RUN_ID = table.Column<long>(type: "bigint", nullable: false),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    DAYS_LATE = table.Column<int>(type: "integer", nullable: false),
                    STAGE_NO = table.Column<int>(type: "integer", nullable: false),
                    BUCKET_NO = table.Column<int>(type: "integer", nullable: false),
                    RATE_PCT = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    BASE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    REQUIRED_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PREVIOUS_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CHANGE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LND_PROVISIONS", x => x.PROVISION_ID);
                    table.ForeignKey(name: "FK_LND_PROVISIONS_LND_LOANS", column: x => x.LOAN_ID,
                        principalTable: "LND_LOANS", principalColumn: "LOAN_ID", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(name: "FK_LND_PROVISIONS_LND_PROVISION_RUNS", column: x => x.PROVISION_RUN_ID,
                        principalTable: "LND_PROVISION_RUNS", principalColumn: "PROVISION_RUN_ID", onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "IX_LND_PROVISIONS_LOAN_ID", table: "LND_PROVISIONS", column: "LOAN_ID");
            migrationBuilder.CreateIndex(name: "IX_LND_PROVISIONS_PROVISION_RUN_ID", table: "LND_PROVISIONS", column: "PROVISION_RUN_ID");

            migrationBuilder.CreateTable(
                name: "WFE_APPROVAL_SKIPS",
                columns: table => new
                {
                    APPROVAL_SKIP_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TYPE_CODE = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_WFE_APPROVAL_SKIPS", x => x.APPROVAL_SKIP_ID));
            migrationBuilder.CreateIndex(name: "IX_WFE_APPROVAL_SKIPS_TYPE_CODE", table: "WFE_APPROVAL_SKIPS", column: "TYPE_CODE");

            migrationBuilder.Sql("""
                INSERT INTO "LND_PARAMETER_VALUES" ("PARAMETER_CODE", "SCOPE_CODE", "VALUE_TEXT", "EFFECTIVE_FROM_DATE", "DECISION_REFERENCE", "REQUEST_REASON",
                    "STATUS_CODE", "REQUESTED_BY", "REQUESTED_AT", "DECIDED_BY", "DECIDED_AT", "DECISION_NOTES", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.code, 'CF', v.val, DATE '2026-01-01', 'EAS 47; FRA Decree 137/2025', 'Default (Ahmed, 23 Dec 2026)',
                       'APPROVED', 'SYSTEM', now(), 'SYSTEM', now(), 'Default', 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('LND.PROVISION_POST', 'true'),
                    ('LND.STAGE_2_AFTER_DAYS', '30'),
                    ('LND.STAGE_3_AFTER_DAYS', '90'),
                    ('LND.WRITE_OFF_FULL_PROVISION', 'true'),
                    ('LND.WRITE_OFF_BOARD', 'true'),
                    ('LND.WRITE_OFF_MEMO', 'true')
                  ) v(code, val)
                 WHERE NOT EXISTS (SELECT 1 FROM "LND_PARAMETER_VALUES" x WHERE x."PARAMETER_CODE" = v.code AND x."SCOPE_CODE" = 'CF');
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "LND_PARAMETER_VALUES" WHERE "PARAMETER_CODE" IN ('LND.PROVISION_POST', 'LND.STAGE_2_AFTER_DAYS', 'LND.STAGE_3_AFTER_DAYS', 'LND.WRITE_OFF_FULL_PROVISION', 'LND.WRITE_OFF_BOARD', 'LND.WRITE_OFF_MEMO') AND "REQUESTED_BY" = 'SYSTEM';""");
            migrationBuilder.DropTable(name: "WFE_APPROVAL_SKIPS");
            migrationBuilder.DropTable(name: "LND_PROVISIONS");
            migrationBuilder.DropTable(name: "LND_PROVISION_RUNS");
            migrationBuilder.DropColumn(name: "PROVISION_AMOUNT", table: "LND_WRITE_OFFS");
            migrationBuilder.DropColumn(name: "CREDIT_MEMO", table: "LND_WRITE_OFFS");
            migrationBuilder.DropColumn(name: "BOARD_DOCUMENT_ID", table: "LND_WRITE_OFFS");
            migrationBuilder.DropColumn(name: "BOARD_RESOLUTION_DATE", table: "LND_WRITE_OFFS");
            migrationBuilder.DropColumn(name: "BOARD_RESOLUTION_NO", table: "LND_WRITE_OFFS");
            migrationBuilder.DropColumn(name: "PROVISION_AMOUNT", table: "LND_LOANS");
        }
    }
}
