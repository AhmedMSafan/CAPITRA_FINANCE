using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Customer complaints (Ahmed, 28 Dec 2026; RFP 4.I.2; FRA Decision 204/2020): CRM_COMPLAINTS (one per complaint, with its deadline and the
    /// reply) and CRM_COMPLAINT_EVENTS (what happened on it, in order, with any document).
    /// </summary>
    public partial class Complaints : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CRM_COMPLAINTS",
                columns: table => new
                {
                    COMPLAINT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    COMPLAINT_NUMBER = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    LOAN_ID = table.Column<long?>(type: "bigint", nullable: true),
                    LOAN_NUMBER = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    CHANNEL_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CATEGORY_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    RECEIVED_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    DOCUMENTS_COMPLETE_DATE = table.Column<DateOnly?>(type: "date", nullable: true),
                    DUE_DATE = table.Column<DateOnly?>(type: "date", nullable: true),
                    DESCRIPTION = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ASSIGNED_TO = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IS_ESCALATED_TO_FRA = table.Column<bool>(type: "boolean", nullable: false),
                    FRA_REFERENCE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RESULT_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    REPLY_TEXT = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    REPLY_CHANNEL_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    REPLY_DATE = table.Column<DateOnly?>(type: "date", nullable: true),
                    CLOSED_DATE = table.Column<DateOnly?>(type: "date", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_CRM_COMPLAINTS", x => x.COMPLAINT_ID));
            migrationBuilder.CreateIndex(name: "UQ_CRM_COMPLAINTS_COMPLAINT_NUMBER", table: "CRM_COMPLAINTS", column: "COMPLAINT_NUMBER", unique: true);
            migrationBuilder.CreateIndex(name: "IX_CRM_COMPLAINTS_CLIENT_ID", table: "CRM_COMPLAINTS", column: "CLIENT_ID");
            migrationBuilder.CreateTable(
                name: "CRM_COMPLAINT_EVENTS",
                columns: table => new
                {
                    COMPLAINT_EVENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    COMPLAINT_ID = table.Column<long>(type: "bigint", nullable: false),
                    EVENT_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    NOTES = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    FILE_NAME = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    MIME_TYPE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    FILE_SIZE_BYTES = table.Column<long?>(type: "bigint", nullable: true),
                    SHA256_HASH = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime?>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_CRM_COMPLAINT_EVENTS", x => x.COMPLAINT_EVENT_ID));
            migrationBuilder.CreateIndex(name: "IX_CRM_COMPLAINT_EVENTS_COMPLAINT_ID", table: "CRM_COMPLAINT_EVENTS", column: "COMPLAINT_ID");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CRM_COMPLAINT_EVENTS");
            migrationBuilder.DropTable(name: "CRM_COMPLAINTS");
        }
    }
}
