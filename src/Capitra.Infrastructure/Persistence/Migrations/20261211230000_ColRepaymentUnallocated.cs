using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Repayment status DRAFT renamed UNALLOCATED (Ahmed, 11 Dec 2026): the money is posted and nothing is allocated yet.
    /// </summary>
    public partial class ColRepaymentUnallocated : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "COL_REPAYMENT_TRANSACTIONS" SET "STATUS_CODE" = 'UNALLOCATED' WHERE "STATUS_CODE" = 'DRAFT';""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""UPDATE "COL_REPAYMENT_TRANSACTIONS" SET "STATUS_CODE" = 'DRAFT' WHERE "STATUS_CODE" = 'UNALLOCATED';""");
        }
    }
}
