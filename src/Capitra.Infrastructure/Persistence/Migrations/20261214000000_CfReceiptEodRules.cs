using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Consumer finance instalments GL (Ahmed, 14 Dec 2026): the accounts 120804-120807, 230803 and 410803-410805 (each copied from an
    /// account of the same kind), and the rules LND_RECEIPT (an instalment payment: Dr the money used / Cr each part paid, the prepayment
    /// fee to income) and LND_EOD (the nightly accrual, late fees and suspense) on each consumer finance product that has none yet.
    /// </summary>
    public partial class CfReceiptEodRules : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                  v_by     text := 'MIGRATION';
                  v_source bigint;
                  v_cat    bigint;
                  v_tmpl   record;
                  v_sv     record;
                  acct     record;
                  prod     record;
                  rl       record;
                  v_ok     boolean := true;
                BEGIN
                  SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'CONSUMER_FINANCE';
                  IF v_source IS NULL THEN
                    RAISE NOTICE 'No journal source CONSUMER_FINANCE: consumer finance receipt and EOD rules skipped (add them in Admin Setup).';
                    RETURN;
                  END IF;

                  INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                       "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                       "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                  SELECT c.code, c.en, c.ar, 'SOURCE_ACCOUNTING', v_source, false, false, true, true, c.descr, v_by, now(), 1
                    FROM (VALUES ('LND_RECEIPT', 'Loan Receipt', 'تحصيل التمويل', 'A customer payment on a finance: the money used against each part paid.'),
                                 ('LND_EOD', 'Loan End of Day', 'إقفال اليوم للتمويل', 'Daily interest accrual, late fees, and moves into and out of suspense.'))
                         AS c(code, en, ar, descr)
                   WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" x WHERE x."CATEGORY_CODE" = c.code);

                  -- the accounts, each with the settings and parent of an account of the same kind
                  FOR acct IN SELECT * FROM (VALUES
                      ('120804', 'Consumer Finance Interest Receivable', 'ذمم عوائد التمويل الاستهلاكي', 'Interest accrued on consumer finances and not paid yet.', 1211, '120801'),
                      ('120805', 'Consumer Finance Late Fee Receivable', 'ذمم غرامات تأخير التمويل الاستهلاكي', 'Late fees charged on consumer finances and not paid yet.', 1212, '120802'),
                      ('120806', 'Consumer Finance Interest in Suspense', 'عوائد التمويل الاستهلاكي المجنبة', 'Contra: interest of consumer finances in non-accrual, not taken to income.', 1213, '120803'),
                      ('120807', 'Consumer Finance Late Fees in Suspense', 'غرامات تأخير التمويل الاستهلاكي المجنبة', 'Contra: late fees of consumer finances in non-accrual, not taken to income.', 1214, '120803'),
                      ('230803', 'Consumer Finance Insurance Payable', 'أقساط تأمين التمويل الاستهلاكي المستحقة', 'Insurance collected with the instalments, owed to the insurer.', 2310, '230802'),
                      ('410803', 'Consumer Finance Interest Income', 'إيرادات عوائد التمويل الاستهلاكي', 'Interest earned on consumer finances.', 4111, '410801'),
                      ('410804', 'Consumer Finance Late Fee Income', 'إيرادات غرامات تأخير التمويل الاستهلاكي', 'Late fees earned on consumer finances.', 4112, '410801'),
                      ('410805', 'Consumer Finance Prepayment Fee Income', 'إيرادات رسوم السداد المعجل للتمويل الاستهلاكي', 'Fees of part prepayments and early settlements of consumer finances.', 4113, '410801'))
                      AS t(code, en, ar, descr, sort, tmpl)
                  LOOP
                    SELECT * INTO v_tmpl FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = acct.tmpl AND "IS_ACTIVE" ORDER BY "ACCOUNT_ID" LIMIT 1;
                    IF v_tmpl."ACCOUNT_ID" IS NULL THEN
                      RAISE NOTICE 'GL account % to copy is missing: % not added.', acct.tmpl, acct.code;
                      v_ok := false;
                      CONTINUE;
                    END IF;
                    IF EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = v_tmpl."COA_ID" AND "ACCOUNT_CODE" = acct.code) THEN
                      IF NOT EXISTS (SELECT 1 FROM "GL_ACCOUNTS" WHERE "COA_ID" = v_tmpl."COA_ID" AND "ACCOUNT_CODE" = acct.code AND "ACCOUNT_NAME_EN" = acct.en) THEN
                        RAISE NOTICE 'GL account % is used by another account: consumer finance GL lines not added.', acct.code;
                        v_ok := false;
                      END IF;
                      CONTINUE;
                    END IF;
                    SELECT * INTO v_sv FROM "GL_COA_SEGMENT_VALUES" WHERE "SEGMENT_VALUE_ID" = v_tmpl."ACCOUNT_SEGMENT_VALUE_ID";
                    IF v_sv."SEGMENT_VALUE_ID" IS NOT NULL THEN
                      INSERT INTO "GL_COA_SEGMENT_VALUES" ("COA_SEGMENT_ID", "VALUE_CODE", "VALUE_NAME_EN", "VALUE_NAME_AR", "DESCRIPTION", "PARENT_VALUE_ID",
                                                           "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_ENABLED", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                                           "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                      SELECT v_sv."COA_SEGMENT_ID", acct.code, acct.en, acct.ar, acct.descr, v_sv."PARENT_VALUE_ID", false, true, true, v_sv."EFFECTIVE_START_DATE", acct.sort, v_by, now(), 1
                       WHERE NOT EXISTS (SELECT 1 FROM "GL_COA_SEGMENT_VALUES" x WHERE x."COA_SEGMENT_ID" = v_sv."COA_SEGMENT_ID" AND x."VALUE_CODE" = acct.code);
                    END IF;
                    INSERT INTO "GL_ACCOUNTS" ("COA_ID", "ACCOUNT_CODE", "ACCOUNT_NAME_EN", "ACCOUNT_NAME_AR", "DESCRIPTION", "PARENT_ACCOUNT_ID",
                                               "ACCOUNT_SEGMENT_VALUE_ID", "ACCOUNT_TYPE", "NORMAL_BALANCE", "FINANCIAL_STATEMENT_CLASS", "CASH_FLOW_CLASS",
                                               "IS_SUMMARY", "IS_POSTING_ALLOWED", "IS_CONTROL_ACCOUNT", "IS_RECONCILIATION", "IS_BRANCH_REQUIRED",
                                               "IS_COST_CENTER_REQUIRED", "IS_BUSINESS_LINE_REQUIRED", "IS_MANUAL_JOURNAL_ALLOWED", "IS_SUBLEDGER_POSTING_ALLOWED",
                                               "IS_CURRENCY_REVALUATION", "IS_RETAINED_EARNINGS", "IS_ACTIVE", "EFFECTIVE_START_DATE", "SORT_ORDER",
                                               "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                    VALUES (v_tmpl."COA_ID", acct.code, acct.en, acct.ar, acct.descr, v_tmpl."PARENT_ACCOUNT_ID",
                            (SELECT "SEGMENT_VALUE_ID" FROM "GL_COA_SEGMENT_VALUES" x WHERE x."COA_SEGMENT_ID" = v_sv."COA_SEGMENT_ID" AND x."VALUE_CODE" = acct.code),
                            v_tmpl."ACCOUNT_TYPE", v_tmpl."NORMAL_BALANCE", v_tmpl."FINANCIAL_STATEMENT_CLASS", v_tmpl."CASH_FLOW_CLASS",
                            false, true, v_tmpl."IS_CONTROL_ACCOUNT", v_tmpl."IS_RECONCILIATION", v_tmpl."IS_BRANCH_REQUIRED",
                            v_tmpl."IS_COST_CENTER_REQUIRED", v_tmpl."IS_BUSINESS_LINE_REQUIRED", v_tmpl."IS_MANUAL_JOURNAL_ALLOWED", v_tmpl."IS_SUBLEDGER_POSTING_ALLOWED",
                            v_tmpl."IS_CURRENCY_REVALUATION", false, true, v_tmpl."EFFECTIVE_START_DATE", acct.sort, v_by, now(), 1);
                  END LOOP;
                  IF NOT v_ok THEN
                    RETURN;
                  END IF;

                  FOR prod IN SELECT "PRODUCT_ID" FROM "ADM_PRODUCTS" WHERE "BUSINESS_LINE_CODE" = 'CONSUMER_FINANCE' LOOP
                    FOR rl IN SELECT * FROM (VALUES ('LND_RECEIPT', 'Instalment payment', 'سداد الأقساط', 50), ('LND_EOD', 'End of day', 'إقفال اليوم', 60))
                        AS t(code, en, ar, prio)
                    LOOP
                      IF NOT EXISTS (SELECT 1 FROM "ADM_PRODUCT_EVENT_RULES" x WHERE x."PRODUCT_ID" = prod."PRODUCT_ID" AND x."RULE_CODE" = rl.code) THEN
                        SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = rl.code;
                        INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR",
                                                               "PRIORITY_NO", "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                        VALUES (prod."PRODUCT_ID", v_source, v_cat, rl.code, rl.en, rl.ar, rl.prio, DATE '2026-01-01', true, v_by, now(), 1);
                      END IF;
                    END LOOP;

                    -- the GL lines, added only to a rule that has none yet
                    INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                                   "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                    SELECT er."PRODUCT_EVENT_RULE_ID", NULL, gl.jn, gl.no, gl.dc, gl.amount, gl.src,
                           CASE WHEN gl.acc IS NULL THEN NULL ELSE (SELECT ga."ACCOUNT_ID" FROM "GL_ACCOUNTS" ga WHERE ga."ACCOUNT_CODE" = gl.acc AND ga."IS_ACTIVE" ORDER BY ga."ACCOUNT_ID" LIMIT 1) END,
                           gl.descr, true, v_by, now(), 1
                      FROM "ADM_PRODUCT_EVENT_RULES" er
                      JOIN (VALUES
                          ('LND_RECEIPT', 1, 10, 'D', 'BANK_RECEIPT_AMOUNT', 'BANK_ACCOUNT', NULL, 'Money used for the finance'),
                          ('LND_RECEIPT', 1, 20, 'D', 'CREDIT_USED_AMOUNT', 'ACCOUNT', '230104', 'Customer credit used'),
                          ('LND_RECEIPT', 1, 30, 'C', 'LATE_FEE_PAID', 'ACCOUNT', '120805', 'Late fee paid'),
                          ('LND_RECEIPT', 1, 40, 'C', 'CHARGES_PAID', 'ACCOUNT', '120802', 'Charges paid'),
                          ('LND_RECEIPT', 1, 50, 'C', 'INSURANCE_PAID', 'ACCOUNT', '230803', 'Insurance paid'),
                          ('LND_RECEIPT', 1, 60, 'C', 'INTEREST_PAID', 'ACCOUNT', '120804', 'Interest paid'),
                          ('LND_RECEIPT', 1, 70, 'C', 'PRINCIPAL_PAID', 'ACCOUNT', '120801', 'Principal paid'),
                          ('LND_RECEIPT', 1, 80, 'C', 'CREDIT_KEPT_AMOUNT', 'ACCOUNT', '230104', 'Kept as customer credit'),
                          ('LND_RECEIPT', 1, 90, 'C', 'PREPAYMENT_FEE_AMOUNT', 'ACCOUNT', '410805', 'Prepayment fee'),
                          ('LND_EOD', 1, 10, 'D', 'INTEREST_ACCRUED', 'ACCOUNT', '120804', 'Interest accrued'),
                          ('LND_EOD', 1, 20, 'C', 'INTEREST_ACCRUED', 'ACCOUNT', '410803', 'Interest income'),
                          ('LND_EOD', 1, 30, 'D', 'INTEREST_SUSPENDED', 'ACCOUNT', '120804', 'Interest accrued, non-accrual'),
                          ('LND_EOD', 1, 40, 'C', 'INTEREST_SUSPENDED', 'ACCOUNT', '120806', 'Interest in suspense'),
                          ('LND_EOD', 1, 50, 'D', 'LATE_FEE_CHARGED', 'ACCOUNT', '120805', 'Late fee charged'),
                          ('LND_EOD', 1, 60, 'C', 'LATE_FEE_CHARGED', 'ACCOUNT', '410804', 'Late fee income'),
                          ('LND_EOD', 1, 70, 'D', 'LATE_FEE_SUSPENDED', 'ACCOUNT', '120805', 'Late fee charged, non-accrual'),
                          ('LND_EOD', 1, 80, 'C', 'LATE_FEE_SUSPENDED', 'ACCOUNT', '120807', 'Late fee in suspense'),
                          ('LND_EOD', 1, 90, 'D', 'INTEREST_TO_SUSPENSE', 'ACCOUNT', '410803', 'Interest income to suspense'),
                          ('LND_EOD', 1, 100, 'C', 'INTEREST_TO_SUSPENSE', 'ACCOUNT', '120806', 'Interest in suspense'),
                          ('LND_EOD', 1, 110, 'D', 'INTEREST_FROM_SUSPENSE', 'ACCOUNT', '120806', 'Interest out of suspense'),
                          ('LND_EOD', 1, 120, 'C', 'INTEREST_FROM_SUSPENSE', 'ACCOUNT', '410803', 'Interest income'),
                          ('LND_EOD', 1, 130, 'D', 'LATE_FEE_TO_SUSPENSE', 'ACCOUNT', '410804', 'Late fee income to suspense'),
                          ('LND_EOD', 1, 140, 'C', 'LATE_FEE_TO_SUSPENSE', 'ACCOUNT', '120807', 'Late fee in suspense'),
                          ('LND_EOD', 1, 150, 'D', 'LATE_FEE_FROM_SUSPENSE', 'ACCOUNT', '120807', 'Late fee out of suspense'),
                          ('LND_EOD', 1, 160, 'C', 'LATE_FEE_FROM_SUSPENSE', 'ACCOUNT', '410804', 'Late fee income'))
                          AS gl(rule, jn, no, dc, amount, src, acc, descr) ON gl.rule = er."RULE_CODE"
                     WHERE er."PRODUCT_ID" = prod."PRODUCT_ID"
                       AND NOT EXISTS (SELECT 1 FROM "ADM_PRODUCT_EVENT_RULE_GL_LINES" x WHERE x."PRODUCT_EVENT_RULE_ID" = er."PRODUCT_EVENT_RULE_ID");
                  END LOOP;
                END $$;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
