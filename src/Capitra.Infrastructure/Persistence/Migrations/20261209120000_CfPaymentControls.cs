using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Consumer finance money-out controls (Ahmed, 9 Dec 2026): when the supplier took the down payment, Delivery confirms its receipt
    /// (DOWN_PAYMENT_CONFIRMED_AT / BY); the supplier is paid only once the checklist is met.
    /// </summary>
    public partial class CfPaymentControls : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(name: "DOWN_PAYMENT_CONFIRMED_AT", table: "LND_LOANS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "DOWN_PAYMENT_CONFIRMED_BY", table: "LND_LOANS", type: "character varying(100)", maxLength: 100, nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "DOWN_PAYMENT_CONFIRMED_AT", table: "LND_LOANS");
            migrationBuilder.DropColumn(name: "DOWN_PAYMENT_CONFIRMED_BY", table: "LND_LOANS");
        }
    }
}
