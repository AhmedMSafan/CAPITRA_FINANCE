using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Payments from bank limits (agreed with Ahmed, 19 Dec 2026): TRS_LIMIT_OVERRIDES (a payment above a business-line rule set to Needs
    /// approval, waiting in the Inbox) and WFE_APPROVAL_DOCUMENTS (the document an approver attaches when the approval type asks for one).
    /// </summary>
    public partial class TrsLimitPayments : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TRS_LIMIT_OVERRIDES",
                columns: table => new
                {
                    OVERRIDE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FACILITY_ID = table.Column<long>(type: "bigint", nullable: false),
                    BUSINESS_LINE_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: true),
                    DISBURSEMENT_ID = table.Column<long>(type: "bigint", nullable: true),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    SHARE_AMOUNT = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    USED_BEFORE = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    REFERENCE = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRS_LIMIT_OVERRIDES", x => x.OVERRIDE_ID);
                });

            migrationBuilder.CreateIndex(name: "IX_TRS_LIMIT_OVERRIDES_DISBURSEMENT_ID", table: "TRS_LIMIT_OVERRIDES", column: "DISBURSEMENT_ID");
            migrationBuilder.CreateIndex(name: "IX_TRS_LIMIT_OVERRIDES_FACILITY_ID", table: "TRS_LIMIT_OVERRIDES", column: "FACILITY_ID");
            migrationBuilder.CreateIndex(name: "IX_TRS_LIMIT_OVERRIDES_LOAN_ID", table: "TRS_LIMIT_OVERRIDES", column: "LOAN_ID");

            migrationBuilder.CreateTable(
                name: "WFE_APPROVAL_DOCUMENTS",
                columns: table => new
                {
                    DOCUMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    INBOX_ITEM_ID = table.Column<long>(type: "bigint", nullable: false),
                    FILE_NAME = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    MIME_TYPE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FILE_SIZE_BYTES = table.Column<long>(type: "bigint", nullable: false),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WFE_APPROVAL_DOCUMENTS", x => x.DOCUMENT_ID);
                });

            migrationBuilder.CreateIndex(name: "UQ_WFE_APPROVAL_DOCUMENTS_INBOX_ITEM_ID", table: "WFE_APPROVAL_DOCUMENTS", column: "INBOX_ITEM_ID", unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "WFE_APPROVAL_DOCUMENTS");
            migrationBuilder.DropTable(name: "TRS_LIMIT_OVERRIDES");
        }
    }
}
