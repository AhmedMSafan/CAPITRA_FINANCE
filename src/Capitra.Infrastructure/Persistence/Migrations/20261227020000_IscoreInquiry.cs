using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>iScore credit inquiries (27 Dec 2026, RFP 7.A.1): LND_ISCORE_INQUIRIES, each inquiry with its answer and report.</summary>
    public partial class IscoreInquiry : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LND_ISCORE_INQUIRIES",
                columns: table => new
                {
                    INQUIRY_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: true),
                    NATIONAL_ID = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SOURCE_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    INQUIRY_REF = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    INQUIRY_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    SCORE = table.Column<int>(type: "integer", nullable: true),
                    RISK_GRADE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    HAS_NEGATIVE_RECORD = table.Column<bool>(type: "boolean", nullable: false),
                    WRITTEN_OFF_FINANCES = table.Column<int>(type: "integer", nullable: false),
                    OTHER_LENDERS_INSTALMENTS_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OTHER_LENDERS_JSON = table.Column<string>(type: "text", nullable: true),
                    NOTES = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FILE_NAME = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    MIME_TYPE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    FILE_SIZE_BYTES = table.Column<long>(type: "bigint", nullable: true),
                    SHA256_HASH = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_LND_ISCORE_INQUIRIES", x => x.INQUIRY_ID));
            migrationBuilder.CreateIndex(name: "IX_LND_ISCORE_INQUIRIES_CLIENT_ID", table: "LND_ISCORE_INQUIRIES", column: "CLIENT_ID");
            migrationBuilder.CreateIndex(name: "IX_LND_ISCORE_INQUIRIES_LOAN_ID", table: "LND_ISCORE_INQUIRIES", column: "LOAN_ID");
        }

        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "LND_ISCORE_INQUIRIES");
    }
}
