using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The business calendar of all of CAPITRA and the business date (agreed with Ahmed, 11 Dec 2026): ADM_WEEKEND_DAYS (Friday and
    /// Saturday) and ADM_HOLIDAYS replace the Treasury copy TRS_CALENDARS (its closed days are copied over); Egypt's public holidays of
    /// 2026 and 2027 are loaded (officeholidays.com, Dec 2026; the Islamic ones of 2027 are expected dates, to be checked when announced).
    /// EOD_DAYS keeps the last day each business day accrued.
    /// </summary>
    public partial class AdmBusinessCalendar : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ADM_HOLIDAYS",
                columns: table => new
                {
                    HOLIDAY_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HOLIDAY_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    NAME_EN = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    NAME_AR = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_ADM_HOLIDAYS", x => x.HOLIDAY_ID));
            migrationBuilder.CreateIndex(name: "UQ_ADM_HOLIDAYS_HOLIDAY_DATE", table: "ADM_HOLIDAYS", column: "HOLIDAY_DATE", unique: true);

            migrationBuilder.CreateTable(
                name: "ADM_WEEKEND_DAYS",
                columns: table => new
                {
                    WEEKEND_DAY_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DAY_OF_WEEK_NO = table.Column<int>(type: "integer", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_ADM_WEEKEND_DAYS", x => x.WEEKEND_DAY_ID));
            migrationBuilder.CreateIndex(name: "UQ_ADM_WEEKEND_DAYS_DAY_OF_WEEK_NO", table: "ADM_WEEKEND_DAYS", column: "DAY_OF_WEEK_NO", unique: true);

            migrationBuilder.AddColumn<DateOnly>(name: "ACCRUED_TO_DATE", table: "EOD_DAYS", type: "date", nullable: true);

            migrationBuilder.Sql(Seed);
            migrationBuilder.DropTable(name: "TRS_CALENDARS");
        }

        internal const string Seed = """
            INSERT INTO "ADM_WEEKEND_DAYS" ("DAY_OF_WEEK_NO", "CREATED_BY", "CREATED_AT", "ROW_VERSION") VALUES (5, 'MIGRATION', now(), 0), (6, 'MIGRATION', now(), 0);

            INSERT INTO "ADM_HOLIDAYS" ("HOLIDAY_DATE", "NAME_EN", "NAME_AR", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
            SELECT DISTINCT ON (c."CALENDAR_DATE") c."CALENDAR_DATE", left(COALESCE(c."HOLIDAY_NAME_EN", 'Holiday'), 160),
                   left(COALESCE(c."HOLIDAY_NAME_AR", c."HOLIDAY_NAME_EN", 'عطلة'), 160), 'MIGRATION', now(), 0
              FROM "TRS_CALENDARS" c
             WHERE c."IS_ACTIVE" AND NOT c."IS_BUSINESS_DAY"
             ORDER BY c."CALENDAR_DATE";

            INSERT INTO "ADM_HOLIDAYS" ("HOLIDAY_DATE", "NAME_EN", "NAME_AR", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
            SELECT v.d::date, v.en, v.ar, 'MIGRATION', now(), 0
              FROM (VALUES
                ('2026-01-07', 'Coptic Christmas', 'عيد الميلاد المجيد'),
                ('2026-01-29', 'Revolution Day, 25 January (moved)', 'عيد ثورة 25 يناير وعيد الشرطة (منقول)'),
                ('2026-03-19', 'Eid al-Fitr holiday', 'إجازة عيد الفطر'),
                ('2026-03-20', 'Eid al-Fitr', 'عيد الفطر'),
                ('2026-03-21', 'Eid al-Fitr, day 2', 'عيد الفطر (اليوم الثاني)'),
                ('2026-03-22', 'Eid al-Fitr, day 3', 'عيد الفطر (اليوم الثالث)'),
                ('2026-03-23', 'Eid al-Fitr, day 4', 'عيد الفطر (اليوم الرابع)'),
                ('2026-04-12', 'Coptic Easter', 'عيد القيامة المجيد'),
                ('2026-04-13', 'Sham El Nessim', 'شم النسيم'),
                ('2026-04-25', 'Sinai Liberation Day', 'عيد تحرير سيناء'),
                ('2026-05-07', 'Labour Day (moved)', 'عيد العمال (منقول)'),
                ('2026-05-26', 'Arafat Day', 'وقفة عرفات'),
                ('2026-05-27', 'Eid al-Adha', 'عيد الأضحى'),
                ('2026-05-28', 'Eid al-Adha, day 2', 'عيد الأضحى (اليوم الثاني)'),
                ('2026-05-29', 'Eid al-Adha, day 3', 'عيد الأضحى (اليوم الثالث)'),
                ('2026-05-30', 'Eid al-Adha, day 4', 'عيد الأضحى (اليوم الرابع)'),
                ('2026-05-31', 'Eid al-Adha, day 5', 'عيد الأضحى (اليوم الخامس)'),
                ('2026-06-18', 'Islamic New Year', 'رأس السنة الهجرية'),
                ('2026-07-02', 'Revolution Day, 30 June (moved)', 'ذكرى ثورة 30 يونيو (منقول)'),
                ('2026-07-23', 'Revolution Day, 23 July', 'عيد ثورة 23 يوليو'),
                ('2026-08-27', 'Prophet''s Birthday', 'المولد النبوي الشريف'),
                ('2026-10-08', 'Armed Forces Day (moved)', 'عيد القوات المسلحة (منقول)'),
                ('2027-01-07', 'Coptic Christmas', 'عيد الميلاد المجيد'),
                ('2027-01-25', 'Revolution Day, 25 January', 'عيد ثورة 25 يناير وعيد الشرطة'),
                ('2027-03-09', 'Eid al-Fitr (expected date)', 'عيد الفطر (موعد متوقع)'),
                ('2027-03-10', 'Eid al-Fitr, day 2 (expected date)', 'عيد الفطر (اليوم الثاني) (موعد متوقع)'),
                ('2027-03-11', 'Eid al-Fitr, day 3 (expected date)', 'عيد الفطر (اليوم الثالث) (موعد متوقع)'),
                ('2027-04-25', 'Sinai Liberation Day', 'عيد تحرير سيناء'),
                ('2027-05-01', 'Labour Day', 'عيد العمال'),
                ('2027-05-02', 'Coptic Easter', 'عيد القيامة المجيد'),
                ('2027-05-03', 'Sham El Nessim', 'شم النسيم'),
                ('2027-05-15', 'Arafat Day (expected date)', 'وقفة عرفات (موعد متوقع)'),
                ('2027-05-16', 'Eid al-Adha (expected date)', 'عيد الأضحى (موعد متوقع)'),
                ('2027-05-17', 'Eid al-Adha, day 2 (expected date)', 'عيد الأضحى (اليوم الثاني) (موعد متوقع)'),
                ('2027-05-18', 'Eid al-Adha, day 3 (expected date)', 'عيد الأضحى (اليوم الثالث) (موعد متوقع)'),
                ('2027-06-06', 'Islamic New Year (expected date)', 'رأس السنة الهجرية (موعد متوقع)'),
                ('2027-06-30', 'Revolution Day, 30 June', 'ذكرى ثورة 30 يونيو'),
                ('2027-07-23', 'Revolution Day, 23 July', 'عيد ثورة 23 يوليو'),
                ('2027-08-14', 'Prophet''s Birthday (expected date)', 'المولد النبوي الشريف (موعد متوقع)'),
                ('2027-10-07', 'Armed Forces Day (expected date)', 'عيد القوات المسلحة (موعد متوقع)')) AS v(d, en, ar)
            ON CONFLICT ("HOLIDAY_DATE") DO NOTHING;
            """;

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ADM_HOLIDAYS");
            migrationBuilder.DropTable(name: "ADM_WEEKEND_DAYS");
            migrationBuilder.DropColumn(name: "ACCRUED_TO_DATE", table: "EOD_DAYS");
        }
    }
}
