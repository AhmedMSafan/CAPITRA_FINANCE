using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// New portfolio defaults (Ahmed, 1 Jan 2027) in Portfolio Purchasing Terms: coverage, margin, admin expense, legal and valuation fees per
    /// unit a new purchased portfolio starts from (FINOVA's starting figures: 20%, 3%, 1%, 300, 500), changed with the terms' approval.
    /// </summary>
    public partial class NewPortfolioDefaults : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "MPP_COVERAGE_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "MPP_MARGIN_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "MPP_ADMIN_EXPENSE_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "MPP_LEGAL_FEE_PER_UNIT", table: "ADM_PRODUCTS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "MPP_VALUATION_FEE_PER_UNIT", table: "ADM_PRODUCTS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_COVERAGE_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_MARGIN_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_ADMIN_EXPENSE_PCT", table: "ADM_PRODUCTS", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_LEGAL_FEE_PER_UNIT", table: "ADM_PRODUCTS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "MPP_PENDING_VALUATION_FEE_PER_UNIT", table: "ADM_PRODUCTS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.Sql("""
                UPDATE "ADM_PRODUCTS" SET "MPP_COVERAGE_PCT" = 20, "MPP_MARGIN_PCT" = 3, "MPP_ADMIN_EXPENSE_PCT" = 1,
                       "MPP_LEGAL_FEE_PER_UNIT" = 300, "MPP_VALUATION_FEE_PER_UNIT" = 500
                 WHERE "PRODUCT_CODE" = 'MTG_PORTFOLIO_PURCHASING';
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "MPP_COVERAGE_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_MARGIN_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_ADMIN_EXPENSE_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_LEGAL_FEE_PER_UNIT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_VALUATION_FEE_PER_UNIT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_COVERAGE_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_MARGIN_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_ADMIN_EXPENSE_PCT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_LEGAL_FEE_PER_UNIT", table: "ADM_PRODUCTS");
            migrationBuilder.DropColumn(name: "MPP_PENDING_VALUATION_FEE_PER_UNIT", table: "ADM_PRODUCTS");
        }
    }
}
