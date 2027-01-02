using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// FRA income check on the customer (Ahmed, 16 Dec 2026): CRM_CLIENTS.MONTHLY_INCOME_AMOUNT, OTHER_LENDERS_INSTALMENTS_AMOUNT and
    /// INCOME_VERIFIED_DATE; New Finance starts from them and saves the figures it used back.
    /// </summary>
    public partial class CrmClientIncome : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(name: "MONTHLY_INCOME_AMOUNT", table: "CRM_CLIENTS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "OTHER_LENDERS_INSTALMENTS_AMOUNT", table: "CRM_CLIENTS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "INCOME_VERIFIED_DATE", table: "CRM_CLIENTS", type: "date", nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "MONTHLY_INCOME_AMOUNT", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "OTHER_LENDERS_INSTALMENTS_AMOUNT", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "INCOME_VERIFIED_DATE", table: "CRM_CLIENTS");
        }
    }
}
