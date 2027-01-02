using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Customer consents (Ahmed, 26 Dec 2026; RFP 4.B.2; Law 151/2020): CRM_CONSENT_TYPES (four types to start, version 1, effective 1 Dec 2026)
    /// and CRM_CLIENT_CONSENTS (each consent given or withdrawn, never edited, with the wording and the signed copy).
    /// </summary>
    public partial class Consents : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CRM_CONSENT_TYPES",
                columns: table => new
                {
                    CONSENT_TYPE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CONSENT_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    NAME_EN = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    WORDING_EN = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    WORDING_AR = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    VERSION_NO = table.Column<int>(type: "integer", nullable: false),
                    EFFECTIVE_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    IS_REQUIRED_FOR_FINANCE = table.Column<bool>(type: "boolean", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "boolean", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "integer", nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_CRM_CONSENT_TYPES", x => x.CONSENT_TYPE_ID));
            migrationBuilder.CreateIndex(name: "UQ_CRM_CONSENT_TYPES_CONSENT_CODE", table: "CRM_CONSENT_TYPES", column: "CONSENT_CODE", unique: true);

            migrationBuilder.CreateTable(
                name: "CRM_CLIENT_CONSENTS",
                columns: table => new
                {
                    CLIENT_CONSENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    CONSENT_TYPE_ID = table.Column<long>(type: "bigint", nullable: false),
                    VERSION_NO = table.Column<int>(type: "integer", nullable: false),
                    WORDING_AR = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ACTION_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ACTION_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    METHOD_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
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
                constraints: table => table.PrimaryKey("PK_CRM_CLIENT_CONSENTS", x => x.CLIENT_CONSENT_ID));
            migrationBuilder.CreateIndex(name: "IX_CRM_CLIENT_CONSENTS_CLIENT_ID_CONSENT_TYPE_ID", table: "CRM_CLIENT_CONSENTS", columns: ["CLIENT_ID", "CONSENT_TYPE_ID"]);

            migrationBuilder.Sql("""
                INSERT INTO "CRM_CONSENT_TYPES" ("CONSENT_CODE", "NAME_EN", "NAME_AR", "WORDING_EN", "WORDING_AR", "IS_REQUIRED_FOR_FINANCE", "SORT_ORDER",
                    "VERSION_NO", "EFFECTIVE_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT v.c, v.en, v.ar, v.we, v.wa, v.req, v.ord, 1, DATE '2026-12-01', TRUE, 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('ISCORE_INQUIRY', 'iScore credit inquiry', 'الاستعلام الائتماني (iScore)', 'I authorise the company to inquire about my credit record at the Egyptian Credit Bureau (iScore) and to report my finances and their payments to it.', 'أوافق على قيام الشركة بالاستعلام عن سجلي الائتماني لدى الشركة المصرية للاستعلام الائتماني (iScore)، وعلى إبلاغها ببيانات التمويلات الممنوحة لي وانتظام سدادها.', TRUE, 1),
                    ('DATA_PROCESSING', 'Personal data processing', 'معالجة البيانات الشخصية', 'I agree that the company collects, keeps and processes my personal data to study, grant and manage my finance, as the Personal Data Protection Law (151/2020) allows.', 'أوافق على قيام الشركة بجمع بياناتي الشخصية وحفظها ومعالجتها لدراسة التمويل ومنحه وإدارته، وفقا لقانون حماية البيانات الشخصية رقم 151 لسنة 2020.', TRUE, 2),
                    ('THIRD_PARTY_SHARING', 'Sharing with third parties', 'مشاركة البيانات مع الغير', 'I agree that the company shares the data needed with the supplier, the insurer and the parties that serve my finance, only for that purpose.', 'أوافق على مشاركة الشركة للبيانات اللازمة مع المورد وشركة التأمين والجهات التي تقدم خدمات متعلقة بالتمويل، وذلك لهذا الغرض فقط.', TRUE, 3),
                    ('MARKETING', 'Offers and marketing', 'العروض والتسويق', 'I agree to receive offers about the company''s products by SMS, WhatsApp, email or phone. I can withdraw this at any time.', 'أوافق على تلقي عروض منتجات الشركة عبر الرسائل النصية أو واتساب أو البريد الإلكتروني أو الهاتف، ويحق لي سحب هذه الموافقة في أي وقت.', FALSE, 4)
                  ) AS v(c, en, ar, we, wa, req, ord);
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CRM_CLIENT_CONSENTS");
            migrationBuilder.DropTable(name: "CRM_CONSENT_TYPES");
        }
    }
}
