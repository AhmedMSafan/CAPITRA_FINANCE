using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Reversing a posted bank transfer (Ahmed, 12 Dec 2026, reverse-preview): who asked for it, when, and its GL transaction set; and the GL
    /// rule COL_BANK_TRANSFER_REVERSED (Dr 230104 / Cr the account's GL), the opposite of COL_BANK_TRANSFER_RECEIVED, for the action
    /// COL_BANK_TRANSFER_REVERSAL.
    /// </summary>
    public partial class ColBankTransferReversal : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "REVERSAL_REQUESTED_BY", table: "COL_REPAYMENT_TRANSACTIONS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "REVERSAL_REQUESTED_AT", table: "COL_REPAYMENT_TRANSACTIONS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.AddColumn<string>(name: "REVERSAL_GL_TRAN_SET_ID", table: "COL_REPAYMENT_TRANSACTIONS", type: "character varying(40)", maxLength: 40, nullable: true);
            migrationBuilder.Sql(Rule);
        }

        internal const string Rule = """
            DO $$
            DECLARE
              v_source  bigint;
              v_cat     bigint;
              v_product bigint;
              v_rule    bigint;
              v_liab    bigint;
            BEGIN
              SELECT "ACCOUNT_ID" INTO v_liab FROM "GL_ACCOUNTS" WHERE "ACCOUNT_CODE" = '230104' ORDER BY "ACCOUNT_ID" LIMIT 1;
              SELECT "PRODUCT_ID" INTO v_product FROM "ADM_PRODUCTS" WHERE "PRODUCT_CODE" = 'CHEQUE_WALLET';
              SELECT "SOURCE_ID" INTO v_source FROM "GL_JOURNAL_SOURCES" WHERE "SOURCE_CODE" = 'FACTORING';
              SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_BANK_TRANSFER';
              IF v_liab IS NULL OR v_product IS NULL OR v_source IS NULL OR v_cat IS NULL THEN
                RAISE NOTICE 'Bank transfer reversal GL rule not created: set it in Admin > Product Event Rules.';
                RETURN;
              END IF;

              SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES"
               WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'COL_BANK_TRANSFER_REVERSED';
              IF v_rule IS NULL THEN
                INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR",
                                                       "PRIORITY_NO", "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES (v_product, v_source, v_cat, 'COL_BANK_TRANSFER_REVERSED', 'Bank transfer reversed', 'عكس تحويل بنكي', 3, DATE '2020-01-01', true,
                        'SYSTEM', now(), 1)
                RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
                INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                               "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                               "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES (v_rule, NULL, 1, 10, 'D', 'TRANSFER_AMOUNT', 'ACCOUNT', v_liab, 'Customer liability: bank transfer reversed', true, 'SYSTEM', now(), 1),
                       (v_rule, NULL, 1, 20, 'C', 'TRANSFER_AMOUNT', 'BANK_ACCOUNT', NULL, 'Bank transfer reversed out of our account', true, 'SYSTEM', now(), 1);
              END IF;

              INSERT INTO "ADM_PRODUCT_ACTIONS" ("PRODUCT_ID", "ACTION_CODE", "PRODUCT_EVENT_RULE_ID", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
              VALUES (v_product, 'COL_BANK_TRANSFER_REVERSAL', v_rule, true, 'SYSTEM', now(), 1)
              ON CONFLICT ("ACTION_CODE") DO NOTHING;
            END $$;
            """;

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_BY", table: "COL_REPAYMENT_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_REQUESTED_AT", table: "COL_REPAYMENT_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "REVERSAL_GL_TRAN_SET_ID", table: "COL_REPAYMENT_TRANSACTIONS");
        }
    }
}
