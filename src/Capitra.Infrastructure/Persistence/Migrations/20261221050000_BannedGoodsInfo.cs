using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The banned goods are for information (Ahmed, 21 Dec 2026): what can be financed is the Goods Categories list, so the switch
    /// LND.BANNED_GOODS_CHECK is gone with its values; the list LND.BANNED_GOODS stays.
    /// </summary>
    public partial class BannedGoodsInfo : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("""DELETE FROM "LND_PARAMETER_VALUES" WHERE "PARAMETER_CODE" = 'LND.BANNED_GOODS_CHECK';""");

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
