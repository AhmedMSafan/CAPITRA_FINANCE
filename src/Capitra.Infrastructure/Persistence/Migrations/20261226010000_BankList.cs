using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// One list of banks (Ahmed, 25 Dec 2026): TRS_BANKS gets IS_WORKING_WITH (true for the banks already there: we work with them). The banks
    /// registered with the Central Bank of Egypt (register of 27 Jan 2026) are added, switched off; then any cheque issuer bank not in the list yet.
    /// A bank is matched by its code or its English name, so none is added twice. Cheques and the customer refund read banks from this list.
    /// </summary>
    public partial class BankList : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(name: "IS_WORKING_WITH", table: "TRS_BANKS", type: "boolean", nullable: false, defaultValue: true);

            migrationBuilder.Sql("""
                INSERT INTO "TRS_BANKS" ("COMPANY_ID", "BANK_CODE", "BANK_NAME_EN", "BANK_NAME_AR", "KYC_STATUS", "IS_ACTIVE", "IS_WORKING_WITH",
                    "RATE_TYPE_CODE", "INTEREST_DAY_BASIS_CODE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 1, v.code, v.en, v.ar, 'CURRENT', TRUE, FALSE, 'FIXED', 'ACTUAL_365', 'SYSTEM', now(), 0
                  FROM (VALUES
                    ('NBE', 'National Bank of Egypt', 'البنك الأهلي المصري'),
                    ('BM', 'Banque Misr', 'بنك مصر'),
                    ('CIB', 'Commercial International Bank', 'البنك التجاري الدولي'),
                    ('HDB', 'Housing and Development Bank', 'بنك التعمير والإسكان'),
                    ('BDC', 'Banque du Caire', 'بنك القاهرة'),
                    ('SCB', 'Suez Canal Bank', 'بنك قناة السويس'),
                    ('AAIB', 'Arab African International Bank', 'البنك العربي الأفريقي الدولي'),
                    ('ABE', 'Agricultural Bank of Egypt', 'البنك الزراعي المصري'),
                    ('EBE', 'Export Development Bank of Egypt', 'البنك المصري لتنمية الصادرات'),
                    ('AIB', 'Arab International Bank', 'المصرف العربي الدولي'),
                    ('FIB', 'Faisal Islamic Bank of Egypt', 'بنك فيصل الإسلامي المصري'),
                    ('EALB', 'Egyptian Arab Land Bank', 'البنك العقاري المصري العربي'),
                    ('IDB', 'Industrial Development Bank of Egypt', 'بنك التنمية الصناعية'),
                    ('UB', 'The United Bank', 'المصرف المتحد'),
                    ('NXT', 'Bank NXT', 'بنك نكست'),
                    ('EGB', 'Egyptian Gulf Bank', 'البنك المصري الخليجي'),
                    ('MID', 'MIDBank', 'ميد بنك'),
                    ('ONE', 'onebank', 'وان بنك'),
                    ('ALEX', 'Alexbank', 'بنك الإسكندرية'),
                    ('ADIB', 'Abu Dhabi Islamic Bank', 'مصرف أبوظبي الإسلامي'),
                    ('ADCB', 'Abu Dhabi Commercial Bank', 'بنك أبوظبي التجاري'),
                    ('MSHQ', 'Mashreq Bank', 'بنك المشرق'),
                    ('CITI', 'Citibank', 'سيتي بنك'),
                    ('ABK', 'Al Ahli Bank of Kuwait', 'البنك الأهلي الكويتي'),
                    ('NBK', 'National Bank of Kuwait', 'بنك الكويت الوطني'),
                    ('QNB', 'QNB Egypt', 'بنك قطر الوطني'),
                    ('SAIB', 'SAIB Bank', 'بنك الشركة المصرفية العربية الدولية'),
                    ('CAE', 'Crédit Agricole Egypt', 'بنك كريدي أجريكول'),
                    ('ABC', 'Bank ABC', 'بنك المؤسسة العربية المصرفية'),
                    ('ARAB', 'Arab Bank', 'البنك العربي'),
                    ('AWB', 'Attijariwafa Bank', 'التجاري وفا بنك'),
                    ('ENBD', 'Emirates NBD', 'بنك الإمارات دبي الوطني'),
                    ('FAB', 'FAB Misr', 'بنك أبوظبي الأول مصر'),
                    ('HSBC', 'HSBC Bank Egypt', 'بنك إتش إس بي سي مصر'),
                    ('BARAKA', 'Al Baraka Bank', 'بنك البركة'),
                    ('NIB', 'National Investment Bank', 'بنك الاستثمار القومي'),
                    ('NSB', 'Nasser Social Bank', 'بنك ناصر الاجتماعي')
                  ) AS v(code, en, ar)
                 WHERE NOT EXISTS (SELECT 1 FROM "TRS_BANKS" b WHERE b."BANK_CODE" = v.code OR upper(trim(b."BANK_NAME_EN")) = upper(v.en));
                """);

            // the cheque issuer banks not in the list yet keep their code, so existing cheques still find their bank
            migrationBuilder.Sql("""
                INSERT INTO "TRS_BANKS" ("COMPANY_ID", "BANK_CODE", "BANK_NAME_EN", "BANK_NAME_AR", "KYC_STATUS", "IS_ACTIVE", "IS_WORKING_WITH",
                    "RATE_TYPE_CODE", "INTEREST_DAY_BASIS_CODE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT 1, i."BANK_CODE", i."BANK_NAME_EN", coalesce(nullif(i."BANK_NAME_AR", ''), i."BANK_NAME_EN"), 'CURRENT', i."IS_ACTIVE", FALSE,
                       'FIXED', 'ACTUAL_365', 'SYSTEM', now(), 0
                  FROM "CHQ_LKP_ISSUER_BANKS" i
                 WHERE NOT EXISTS (SELECT 1 FROM "TRS_BANKS" b WHERE b."BANK_CODE" = i."BANK_CODE" OR upper(trim(b."BANK_NAME_EN")) = upper(trim(i."BANK_NAME_EN")));
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "TRS_BANKS" b WHERE NOT b."IS_WORKING_WITH" AND b."CREATED_BY" = 'SYSTEM'
                   AND NOT EXISTS (SELECT 1 FROM "TRS_BANK_ACCOUNTS" a WHERE a."BANK_ID" = b."BANK_ID");
                """);
            migrationBuilder.DropColumn(name: "IS_WORKING_WITH", table: "TRS_BANKS");
        }
    }
}
