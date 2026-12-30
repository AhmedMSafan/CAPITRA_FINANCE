using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>Regulatory Reports › the FRA reports (Ahmed, 30 Dec 2026; RFP 6.E.3): REG_REPORT_FILES, one row per report file made.</summary>
    public partial class RegReportFiles : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "REG_REPORT_FILES",
                columns: table => new
                {
                    REPORT_FILE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    REPORT_CODE = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PERIOD_START_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PERIOD_END_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    FILE_NAME = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_REG_REPORT_FILES", x => x.REPORT_FILE_ID));
            migrationBuilder.CreateIndex(name: "IX_REG_REPORT_FILES_REPORT_CODE_PERIOD_START_DATE", table: "REG_REPORT_FILES",
                columns: new[] { "REPORT_CODE", "PERIOD_START_DATE" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "REG_REPORT_FILES");
        }
    }
}
