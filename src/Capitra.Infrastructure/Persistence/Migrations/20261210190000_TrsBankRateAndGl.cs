using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Treasury step 1 (agreed with Ahmed, 10 Dec 2026): a bank's default rate (floating: an Admin rate index + margin %, or fixed), day
    /// basis and interest payment, and its three GL accounts (principal, accrued interest payable, interest expense). A facility uses the
    /// bank's rate unless it overrides it with its own rate index and margin %. A facility that already had its own rate keeps it.
    /// </summary>
    public partial class TrsBankRateAndGl : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "RATE_TYPE_CODE", table: "TRS_BANKS", type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "FLOATING");
            migrationBuilder.AddColumn<long>(name: "RATE_INDEX_ID", table: "TRS_BANKS", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MARGIN_PCT", table: "TRS_BANKS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "FIXED_RATE_PCT", table: "TRS_BANKS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<string>(name: "INTEREST_DAY_BASIS_CODE", table: "TRS_BANKS", type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "ACTUAL_365");
            migrationBuilder.AddColumn<string>(name: "INTEREST_PAYMENT_CODE", table: "TRS_BANKS", type: "character varying(30)", maxLength: 30, nullable: true);
            migrationBuilder.AddColumn<string>(name: "PRINCIPAL_GL_CODE", table: "TRS_BANKS", type: "character varying(80)", maxLength: 80, nullable: true);
            migrationBuilder.AddColumn<string>(name: "INTEREST_PAYABLE_GL_CODE", table: "TRS_BANKS", type: "character varying(80)", maxLength: 80, nullable: true);
            migrationBuilder.AddColumn<string>(name: "INTEREST_EXPENSE_GL_CODE", table: "TRS_BANKS", type: "character varying(80)", maxLength: 80, nullable: true);
            migrationBuilder.CreateIndex(name: "IX_TRS_BANKS_RATE_INDEX_ID", table: "TRS_BANKS", column: "RATE_INDEX_ID");
            migrationBuilder.AddForeignKey(name: "FK_TRS_BANKS_ADM_RATE_INDEXES", table: "TRS_BANKS", column: "RATE_INDEX_ID",
                principalTable: "ADM_RATE_INDEXES", principalColumn: "RATE_INDEX_ID", onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddColumn<bool>(name: "IS_BANK_RATE_USED", table: "TRS_CREDIT_FACILITIES", type: "boolean", nullable: false, defaultValue: true);
            migrationBuilder.AddColumn<long>(name: "RATE_INDEX_ID", table: "TRS_CREDIT_FACILITIES", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MARGIN_PCT", table: "TRS_CREDIT_FACILITIES", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.CreateIndex(name: "IX_TRS_CREDIT_FACILITIES_RATE_INDEX_ID", table: "TRS_CREDIT_FACILITIES", column: "RATE_INDEX_ID");
            migrationBuilder.AddForeignKey(name: "FK_TRS_CREDIT_FACILITIES_ADM_RATE_INDEXES", table: "TRS_CREDIT_FACILITIES", column: "RATE_INDEX_ID",
                principalTable: "ADM_RATE_INDEXES", principalColumn: "RATE_INDEX_ID", onDelete: ReferentialAction.Restrict);

            // a facility that already had its own rate keeps it: its margin moves from basis points to percent
            migrationBuilder.Sql("""
                UPDATE "TRS_CREDIT_FACILITIES"
                   SET "IS_BANK_RATE_USED" = false, "MARGIN_PCT" = "MARGIN_BPS" / 100
                 WHERE "BASE_RATE_CODE" IS NOT NULL OR "MARGIN_BPS" IS NOT NULL OR "ALL_IN_RATE_PCT" IS NOT NULL;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_TRS_CREDIT_FACILITIES_ADM_RATE_INDEXES", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropIndex(name: "IX_TRS_CREDIT_FACILITIES_RATE_INDEX_ID", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "IS_BANK_RATE_USED", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "RATE_INDEX_ID", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "MARGIN_PCT", table: "TRS_CREDIT_FACILITIES");

            migrationBuilder.DropForeignKey(name: "FK_TRS_BANKS_ADM_RATE_INDEXES", table: "TRS_BANKS");
            migrationBuilder.DropIndex(name: "IX_TRS_BANKS_RATE_INDEX_ID", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "RATE_TYPE_CODE", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "RATE_INDEX_ID", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "MARGIN_PCT", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "FIXED_RATE_PCT", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "INTEREST_DAY_BASIS_CODE", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "INTEREST_PAYMENT_CODE", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "PRINCIPAL_GL_CODE", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "INTEREST_PAYABLE_GL_CODE", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "INTEREST_EXPENSE_GL_CODE", table: "TRS_BANKS");
        }
    }
}
