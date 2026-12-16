using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collections Phase 1 (Ahmed, 16 Dec 2026, Previews 8 and 9): COL_COLLECTION_CASES (the collector and the next action of an overdue
    /// finance), COL_COLLECTION_CONTACTS (calls, SMS, WhatsApp, visits and letters logged by the collector) and COL_PROMISES_TO_PAY; the
    /// roles Collector (COLLECTION.VIEW + WORK) and Collections supervisor (+ ASSIGN).
    /// </summary>
    public partial class ColCollectionsPhase1 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COL_COLLECTION_CASES",
                columns: table => new
                {
                    CASE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    COLLECTOR_USER_NAME = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ASSIGNED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ASSIGNED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NEXT_ACTION_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    NEXT_ACTION_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_COLLECTION_CASES", x => x.CASE_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_COLLECTION_CASES_LOAN_ID", table: "COL_COLLECTION_CASES", column: "LOAN_ID", unique: true);
            migrationBuilder.CreateIndex(name: "IX_COL_COLLECTION_CASES_COLLECTOR_USER_NAME", table: "COL_COLLECTION_CASES", column: "COLLECTOR_USER_NAME");
            migrationBuilder.CreateTable(
                name: "COL_COLLECTION_CONTACTS",
                columns: table => new
                {
                    CONTACT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    CHANNEL_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OUTCOME_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    NOTE = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CONTACT_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NEXT_ACTION_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    NEXT_ACTION_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    PROMISE_ID = table.Column<long>(type: "bigint", nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_COLLECTION_CONTACTS", x => x.CONTACT_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_COLLECTION_CONTACTS_CLIENT_ID", table: "COL_COLLECTION_CONTACTS", column: "CLIENT_ID");
            migrationBuilder.CreateIndex(name: "IX_COL_COLLECTION_CONTACTS_LOAN_ID", table: "COL_COLLECTION_CONTACTS", column: "LOAN_ID");
            migrationBuilder.CreateTable(
                name: "COL_PROMISES_TO_PAY",
                columns: table => new
                {
                    PROMISE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    MADE_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PAY_BY_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PAID_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CLOSED_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_PROMISES_TO_PAY", x => x.PROMISE_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_PROMISES_TO_PAY_LOAN_ID", table: "COL_PROMISES_TO_PAY", column: "LOAN_ID");

            // the two roles (agreed 16 Dec 2026): Collector works the finances assigned to them; Collections supervisor also assigns
            migrationBuilder.Sql("""
                INSERT INTO "SEC_ROLES" ("ROLE_ID", "ROLE_NAME", "NORMALIZED_ROLE_NAME", "CONCURRENCY_STAMP", "DESCRIPTION", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT gen_random_uuid()::text, v.name, upper(v.name), gen_random_uuid()::text, v.descr, 'SYSTEM', now(), 1
                  FROM (VALUES ('Collector', 'Collections: works the overdue finances assigned to them (contacts, promises to pay)'),
                               ('Collections supervisor', 'Collections: works all overdue finances and assigns them to collectors')) v(name, descr)
                 WHERE NOT EXISTS (SELECT 1 FROM "SEC_ROLES" r WHERE r."NORMALIZED_ROLE_NAME" = upper(v.name));
                INSERT INTO "SEC_ROLE_CLAIMS" ("ROLE_ID", "CLAIM_TYPE", "CLAIM_VALUE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT r."ROLE_ID", 'permission', v.perm, 'SYSTEM', now(), 1
                  FROM (VALUES ('COLLECTOR', 'COLLECTION.VIEW'), ('COLLECTOR', 'COLLECTION.WORK'),
                               ('COLLECTIONS SUPERVISOR', 'COLLECTION.VIEW'), ('COLLECTIONS SUPERVISOR', 'COLLECTION.WORK'),
                               ('COLLECTIONS SUPERVISOR', 'COLLECTION.ASSIGN')) v(role, perm)
                  JOIN "SEC_ROLES" r ON r."NORMALIZED_ROLE_NAME" = v.role
                 WHERE NOT EXISTS (SELECT 1 FROM "SEC_ROLE_CLAIMS" c WHERE c."ROLE_ID" = r."ROLE_ID" AND c."CLAIM_TYPE" = 'permission' AND c."CLAIM_VALUE" = v.perm);
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "COL_COLLECTION_CASES");
            migrationBuilder.DropTable(name: "COL_COLLECTION_CONTACTS");
            migrationBuilder.DropTable(name: "COL_PROMISES_TO_PAY");
            migrationBuilder.Sql("""
                DELETE FROM "SEC_ROLE_CLAIMS" WHERE "ROLE_ID" IN (SELECT "ROLE_ID" FROM "SEC_ROLES" WHERE "NORMALIZED_ROLE_NAME" IN ('COLLECTOR', 'COLLECTIONS SUPERVISOR'));
                DELETE FROM "SEC_USER_ROLES" WHERE "ROLE_ID" IN (SELECT "ROLE_ID" FROM "SEC_ROLES" WHERE "NORMALIZED_ROLE_NAME" IN ('COLLECTOR', 'COLLECTIONS SUPERVISOR'));
                DELETE FROM "SEC_ROLES" WHERE "NORMALIZED_ROLE_NAME" IN ('COLLECTOR', 'COLLECTIONS SUPERVISOR');
                """);
        }
    }
}
