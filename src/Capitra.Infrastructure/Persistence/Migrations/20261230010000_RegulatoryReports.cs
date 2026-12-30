using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Regulatory Reports (Ahmed, 30 Dec 2026; RFP 6.E.2): REG_ISCORE_FILES, one row per iScore monthly data file made, with the file itself.
    /// </summary>
    public partial class RegulatoryReports : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "REG_ISCORE_FILES",
                columns: table => new
                {
                    ISCORE_FILE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PERIOD_MONTH = table.Column<DateOnly>(type: "date", nullable: false),
                    DUE_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    FILE_NAME = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: false),
                    CONSUMER_FINANCE_ROWS = table.Column<int>(type: "integer", nullable: false),
                    FACTORING_ROWS = table.Column<int>(type: "integer", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_REG_ISCORE_FILES", x => x.ISCORE_FILE_ID));
            migrationBuilder.CreateIndex(name: "IX_REG_ISCORE_FILES_PERIOD_MONTH", table: "REG_ISCORE_FILES", column: "PERIOD_MONTH");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "REG_ISCORE_FILES");
        }
    }
}
