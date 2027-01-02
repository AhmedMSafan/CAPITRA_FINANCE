using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Commercial papers (Decree 869/2021 Cl 4.5; Ahmed, 21 Dec 2026, Preview 61, A5): a product's terms say whether the customer gives cheques or
    /// promissory notes, how many, which step waits for them and when they are handed back. Existing products keep No (nothing changes until a
    /// product version turns it on); LND_COMMERCIAL_PAPERS holds each paper.
    /// </summary>
    public partial class CfPapers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(name: "IS_PAPERS_REQUIRED", table: "LND_PRODUCT_VERSIONS", type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<string>(name: "PAPER_TYPE_CODE", table: "LND_PRODUCT_VERSIONS", type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "CHEQUE");
            migrationBuilder.AddColumn<string>(name: "PAPER_COUNT_CODE", table: "LND_PRODUCT_VERSIONS", type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "PER_INSTALMENT");
            migrationBuilder.AddColumn<string>(name: "PAPERS_CHECK_STEP_CODE", table: "LND_PRODUCT_VERSIONS", type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "CF_DELIVERY");
            migrationBuilder.AddColumn<bool>(name: "IS_PAPER_RETURN_ON_PAYMENT", table: "LND_PRODUCT_VERSIONS", type: "boolean", nullable: false, defaultValue: true);
            migrationBuilder.AddColumn<bool>(name: "IS_PAPER_RETURN_AT_CLEARANCE", table: "LND_PRODUCT_VERSIONS", type: "boolean", nullable: false, defaultValue: true);

            migrationBuilder.CreateTable(
                name: "LND_COMMERCIAL_PAPERS",
                columns: table => new
                {
                    PAPER_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    PAPER_TYPE_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    INSTALLMENT_NO = table.Column<int>(type: "integer", nullable: true),
                    PAPER_NO = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    BANK_NAME = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DUE_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PAPER_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RECEIVED_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    RETURNED_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    RETURNED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LND_COMMERCIAL_PAPERS", x => x.PAPER_ID);
                    table.ForeignKey(name: "FK_LND_COMMERCIAL_PAPERS_LND_LOANS", column: x => x.LOAN_ID,
                        principalTable: "LND_LOANS", principalColumn: "LOAN_ID", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_LND_COMMERCIAL_PAPERS_LOAN_ID", table: "LND_COMMERCIAL_PAPERS", column: "LOAN_ID");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "LND_COMMERCIAL_PAPERS");
            migrationBuilder.DropColumn(name: "IS_PAPERS_REQUIRED", table: "LND_PRODUCT_VERSIONS");
            migrationBuilder.DropColumn(name: "PAPER_TYPE_CODE", table: "LND_PRODUCT_VERSIONS");
            migrationBuilder.DropColumn(name: "PAPER_COUNT_CODE", table: "LND_PRODUCT_VERSIONS");
            migrationBuilder.DropColumn(name: "PAPERS_CHECK_STEP_CODE", table: "LND_PRODUCT_VERSIONS");
            migrationBuilder.DropColumn(name: "IS_PAPER_RETURN_ON_PAYMENT", table: "LND_PRODUCT_VERSIONS");
            migrationBuilder.DropColumn(name: "IS_PAPER_RETURN_AT_CLEARANCE", table: "LND_PRODUCT_VERSIONS");
        }
    }
}
