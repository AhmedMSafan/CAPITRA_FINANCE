using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>A finance's cancellation pays the customer back at approval (Ahmed, 29 Dec 2026): from which account, to which, how much, and its GL.</summary>
    public partial class CancellationRefund : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(name: "REFUND_FROM_ACCOUNT_ID", table: "LND_CF_CANCELLATIONS", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<long>(name: "REFUND_TO_BANK_ACCOUNT_ID", table: "LND_CF_CANCELLATIONS", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<string>(name: "REFUND_TO_BANK_NAME", table: "LND_CF_CANCELLATIONS", type: "character varying(150)", maxLength: 150, nullable: true);
            migrationBuilder.AddColumn<string>(name: "REFUND_TO_ACCOUNT_NO", table: "LND_CF_CANCELLATIONS", type: "character varying(60)", maxLength: 60, nullable: true);
            migrationBuilder.AddColumn<string>(name: "REFUND_TO_TEXT", table: "LND_CF_CANCELLATIONS", type: "character varying(300)", maxLength: 300, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "REFUNDED_AMOUNT", table: "LND_CF_CANCELLATIONS", type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<string>(name: "REFUND_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS", type: "character varying(50)", maxLength: 50, nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "REFUND_FROM_ACCOUNT_ID", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "REFUND_TO_BANK_ACCOUNT_ID", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "REFUND_TO_BANK_NAME", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "REFUND_TO_ACCOUNT_NO", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "REFUND_TO_TEXT", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "REFUNDED_AMOUNT", table: "LND_CF_CANCELLATIONS");
            migrationBuilder.DropColumn(name: "REFUND_GL_TRAN_SET_ID", table: "LND_CF_CANCELLATIONS");
        }
    }
}
