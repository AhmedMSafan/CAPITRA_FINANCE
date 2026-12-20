using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Company profile (Ahmed, 21 Dec 2026, Preview 61): the primary legal entity gets its legal form, FRA licence date, activity start,
    /// licensed activities and capital (Law 18/2020 Art 9); the company's logo, shareholders, board members and the profile's history get
    /// their own tables.
    /// </summary>
    public partial class CompanyProfile : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "LEGAL_FORM_CODE", table: "FIN_LEGAL_ENTITIES", type: "character varying(30)", maxLength: 30, nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "FRA_LICENCE_DATE", table: "FIN_LEGAL_ENTITIES", type: "date", nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "ACTIVITY_START_DATE", table: "FIN_LEGAL_ENTITIES", type: "date", nullable: true);
            migrationBuilder.AddColumn<string>(name: "LICENSED_ACTIVITIES", table: "FIN_LEGAL_ENTITIES", type: "character varying(500)", maxLength: 500, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "ISSUED_CAPITAL_AMOUNT", table: "FIN_LEGAL_ENTITIES", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "PAID_CAPITAL_AMOUNT", table: "FIN_LEGAL_ENTITIES", type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);

            migrationBuilder.CreateTable(
                name: "FIN_BOARD_MEMBERS",
                columns: table => new
                {
                    BOARD_MEMBER_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LEGAL_ENTITY_ID = table.Column<long>(type: "bigint", nullable: false),
                    MEMBER_NAME = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BOARD_ROLE_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    GENDER_CODE = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false),
                    IS_INDEPENDENT = table.Column<bool>(type: "boolean", nullable: false),
                    IS_EXECUTIVE = table.Column<bool>(type: "boolean", nullable: false),
                    REPRESENTS = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    START_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    END_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    SCREENING_RESULT_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SCREENED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SCREENED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SORT_ORDER = table.Column<int>(type: "integer", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FIN_BOARD_MEMBERS", x => x.BOARD_MEMBER_ID);
                    table.ForeignKey(name: "FK_FIN_BOARD_MEMBERS_FIN_LEGAL_ENTITIES", column: x => x.LEGAL_ENTITY_ID,
                        principalTable: "FIN_LEGAL_ENTITIES", principalColumn: "LEGAL_ENTITY_ID", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FIN_COMPANY_HISTORY",
                columns: table => new
                {
                    HISTORY_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LEGAL_ENTITY_ID = table.Column<long>(type: "bigint", nullable: false),
                    AREA_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ACTION_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DETAILS = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FIN_COMPANY_HISTORY", x => x.HISTORY_ID);
                    table.ForeignKey(name: "FK_FIN_COMPANY_HISTORY_FIN_LEGAL_ENTITIES", column: x => x.LEGAL_ENTITY_ID,
                        principalTable: "FIN_LEGAL_ENTITIES", principalColumn: "LEGAL_ENTITY_ID", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FIN_COMPANY_LOGOS",
                columns: table => new
                {
                    LOGO_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LEGAL_ENTITY_ID = table.Column<long>(type: "bigint", nullable: false),
                    FILE_NAME = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    MIME_TYPE = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FILE_SIZE_BYTES = table.Column<long>(type: "bigint", nullable: false),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FIN_COMPANY_LOGOS", x => x.LOGO_ID);
                    table.ForeignKey(name: "FK_FIN_COMPANY_LOGOS_FIN_LEGAL_ENTITIES", column: x => x.LEGAL_ENTITY_ID,
                        principalTable: "FIN_LEGAL_ENTITIES", principalColumn: "LEGAL_ENTITY_ID", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FIN_SHAREHOLDERS",
                columns: table => new
                {
                    SHAREHOLDER_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LEGAL_ENTITY_ID = table.Column<long>(type: "bigint", nullable: false),
                    SHAREHOLDER_NAME = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    HOLDER_TYPE_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SHARE_PCT = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    BENEFICIAL_OWNER = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FRA_STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FRA_REFERENCE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    FRA_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    SCREENING_RESULT_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SCREENED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SCREENED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SORT_ORDER = table.Column<int>(type: "integer", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FIN_SHAREHOLDERS", x => x.SHAREHOLDER_ID);
                    table.ForeignKey(name: "FK_FIN_SHAREHOLDERS_FIN_LEGAL_ENTITIES", column: x => x.LEGAL_ENTITY_ID,
                        principalTable: "FIN_LEGAL_ENTITIES", principalColumn: "LEGAL_ENTITY_ID", onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_FIN_BOARD_MEMBERS_LEGAL_ENTITY_ID", table: "FIN_BOARD_MEMBERS", column: "LEGAL_ENTITY_ID");
            migrationBuilder.CreateIndex(name: "IX_FIN_COMPANY_HISTORY_LEGAL_ENTITY_ID", table: "FIN_COMPANY_HISTORY", column: "LEGAL_ENTITY_ID");
            migrationBuilder.CreateIndex(name: "UQ_FIN_COMPANY_LOGOS_LEGAL_ENTITY_ID", table: "FIN_COMPANY_LOGOS", column: "LEGAL_ENTITY_ID", unique: true);
            migrationBuilder.CreateIndex(name: "IX_FIN_SHAREHOLDERS_LEGAL_ENTITY_ID", table: "FIN_SHAREHOLDERS", column: "LEGAL_ENTITY_ID");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "FIN_BOARD_MEMBERS");
            migrationBuilder.DropTable(name: "FIN_COMPANY_HISTORY");
            migrationBuilder.DropTable(name: "FIN_COMPANY_LOGOS");
            migrationBuilder.DropTable(name: "FIN_SHAREHOLDERS");
            migrationBuilder.DropColumn(name: "LEGAL_FORM_CODE", table: "FIN_LEGAL_ENTITIES");
            migrationBuilder.DropColumn(name: "FRA_LICENCE_DATE", table: "FIN_LEGAL_ENTITIES");
            migrationBuilder.DropColumn(name: "ACTIVITY_START_DATE", table: "FIN_LEGAL_ENTITIES");
            migrationBuilder.DropColumn(name: "LICENSED_ACTIVITIES", table: "FIN_LEGAL_ENTITIES");
            migrationBuilder.DropColumn(name: "ISSUED_CAPITAL_AMOUNT", table: "FIN_LEGAL_ENTITIES");
            migrationBuilder.DropColumn(name: "PAID_CAPITAL_AMOUNT", table: "FIN_LEGAL_ENTITIES");
        }
    }
}
