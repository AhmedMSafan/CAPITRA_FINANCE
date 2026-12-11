using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collection > New Bank Transfer (agreed with Ahmed, 11 Dec 2026, bank-transfer-preview): the current account the customer paid into
    /// (DEPOSIT_ACCOUNT_ID), the proof of payment (COL_REPAYMENT_DOCUMENTS), and the approval by a second user (COL_BANK_TRANSFER_APPROVAL,
    /// role COL_APPROVER) when Collection Settings ask for it. The GL rule COL_BANK_TRANSFER_RECEIVED (Dr the account's GL / Cr 230104
    /// Customer Unallocated Receipts) is linked to the action COL_BANK_TRANSFER when product CHEQUE_WALLET and account 230104 exist
    /// (as for cheque collection); otherwise it is set up in Admin > Product Event Rules.
    /// </summary>
    public partial class ColBankTransferApproval : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(name: "DEPOSIT_ACCOUNT_ID", table: "COL_REPAYMENT_TRANSACTIONS", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<long>(name: "WORKFLOW_INSTANCE_ID", table: "COL_REPAYMENT_TRANSACTIONS", type: "bigint", nullable: true);
            migrationBuilder.AddColumn<string>(name: "APPROVED_BY", table: "COL_REPAYMENT_TRANSACTIONS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateTime>(name: "APPROVED_AT", table: "COL_REPAYMENT_TRANSACTIONS", type: "timestamp with time zone", nullable: true);
            migrationBuilder.CreateIndex(name: "IX_COL_REPAYMENT_TRANSACTIONS_DEPOSIT_ACCOUNT_ID", table: "COL_REPAYMENT_TRANSACTIONS", column: "DEPOSIT_ACCOUNT_ID");
            migrationBuilder.AddForeignKey(name: "FK_COL_REPAYMENT_TRANSACTIONS_TRS_BANK_ACCOUNTS", table: "COL_REPAYMENT_TRANSACTIONS",
                column: "DEPOSIT_ACCOUNT_ID", principalTable: "TRS_BANK_ACCOUNTS", principalColumn: "ACCOUNT_ID", onDelete: ReferentialAction.Restrict);

            migrationBuilder.CreateTable(
                name: "COL_REPAYMENT_DOCUMENTS",
                columns: table => new
                {
                    DOCUMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    REPAYMENT_TXN_ID = table.Column<long>(type: "bigint", nullable: false),
                    FILE_NAME = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    MIME_TYPE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FILE_SIZE_BYTES = table.Column<long>(type: "bigint", nullable: false),
                    FILE_BLOB = table.Column<byte[]>(type: "bytea", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_COL_REPAYMENT_DOCUMENTS", x => x.DOCUMENT_ID);
                    table.ForeignKey(name: "FK_COL_REPAYMENT_DOCUMENTS_COL_REPAYMENT_TRANSACTIONS", column: x => x.REPAYMENT_TXN_ID,
                        principalTable: "COL_REPAYMENT_TRANSACTIONS", principalColumn: "REPAYMENT_TXN_ID", onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "UQ_COL_REPAYMENT_DOCUMENTS_REPAYMENT_TXN_ID", table: "COL_REPAYMENT_DOCUMENTS", column: "REPAYMENT_TXN_ID", unique: true);

            migrationBuilder.Sql($"""
                INSERT INTO "WFE_WORKFLOW_DEFINITIONS"
                    ("WORKFLOW_CODE", "WORKFLOW_NAME", "VERSION_NO", "DEFINITION_STATUS", "BPMN_XML", "DESCRIPTION", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES ('COL_BANK_TRANSFER_APPROVAL', 'Bank Transfer Approval', '1', 'released', '{Bpmn.Replace("'", "''", StringComparison.Ordinal)}',
                        'A customer''s bank transfer (Collection): another user approves it, which posts it to GL and to the current account, or rejects it.',
                        TRUE, 'SYSTEM', now(), 0)
                ON CONFLICT ("WORKFLOW_CODE") DO NOTHING;

                INSERT INTO "SEC_ROLES" ("ROLE_ID", "ROLE_NAME", "NORMALIZED_ROLE_NAME", "CONCURRENCY_STAMP", "DESCRIPTION", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT gen_random_uuid()::text, 'COL_APPROVER', 'COL_APPROVER', gen_random_uuid()::text,
                       'Collection: approves or rejects customers'' bank transfers (workflow step)', 'SYSTEM', now(), 1
                 WHERE NOT EXISTS (SELECT 1 FROM "SEC_ROLES" WHERE "NORMALIZED_ROLE_NAME" = 'COL_APPROVER');
                INSERT INTO "SEC_ROLE_CLAIMS" ("ROLE_ID", "CLAIM_TYPE", "CLAIM_VALUE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                SELECT r."ROLE_ID", 'permission', 'COLLECTION.VIEW', 'SYSTEM', now(), 1
                  FROM "SEC_ROLES" r
                 WHERE r."NORMALIZED_ROLE_NAME" = 'COL_APPROVER'
                   AND NOT EXISTS (SELECT 1 FROM "SEC_ROLE_CLAIMS" c WHERE c."ROLE_ID" = r."ROLE_ID" AND c."CLAIM_TYPE" = 'permission' AND c."CLAIM_VALUE" = 'COLLECTION.VIEW');
                """);
            migrationBuilder.Sql(GlRule);
        }

        /// <summary>The GL rule of the bank transfer, like cheque collection's: only when its product, account and source are there.</summary>
        internal const string GlRule = """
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
              IF v_liab IS NULL OR v_product IS NULL OR v_source IS NULL THEN
                RAISE NOTICE 'Bank transfer GL rule not created (account 230104, product CHEQUE_WALLET or source FACTORING missing): set it in Admin > Product Event Rules.';
                RETURN;
              END IF;

              INSERT INTO "GL_JOURNAL_CATEGORIES" ("CATEGORY_CODE", "CATEGORY_NAME_EN", "CATEGORY_NAME_AR", "CATEGORY_TYPE", "DEFAULT_SOURCE_ID",
                                                   "IS_REVERSAL_REQUIRED", "IS_MANUAL_ALLOWED", "IS_IMPORT_ALLOWED", "IS_ACTIVE", "DESCRIPTION",
                                                   "CREATED_BY", "CREATED_AT", "ROW_VERSION")
              SELECT 'COL_BANK_TRANSFER', 'Bank Transfers Received', 'تحويلات بنكية مستلمة', 'SOURCE_ACCOUNTING', v_source, false, false, true, true,
                     'Customers'' bank transfers into our current accounts: owed to the customer until allocated.', 'SYSTEM', now(), 1
               WHERE NOT EXISTS (SELECT 1 FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_BANK_TRANSFER');
              SELECT "CATEGORY_ID" INTO v_cat FROM "GL_JOURNAL_CATEGORIES" WHERE "CATEGORY_CODE" = 'COL_BANK_TRANSFER';

              SELECT "PRODUCT_EVENT_RULE_ID" INTO v_rule FROM "ADM_PRODUCT_EVENT_RULES"
               WHERE "PRODUCT_ID" = v_product AND "RULE_CODE" = 'COL_BANK_TRANSFER_RECEIVED';
              IF v_rule IS NULL THEN
                INSERT INTO "ADM_PRODUCT_EVENT_RULES" ("PRODUCT_ID", "JOURNAL_SOURCE_ID", "JOURNAL_CATEGORY_ID", "RULE_CODE", "RULE_NAME_EN", "RULE_NAME_AR",
                                                       "PRIORITY_NO", "EFFECTIVE_FROM_DATE", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES (v_product, v_source, v_cat, 'COL_BANK_TRANSFER_RECEIVED', 'Bank transfer received', 'استلام تحويل بنكي', 3, DATE '2020-01-01', true,
                        'SYSTEM', now(), 1)
                RETURNING "PRODUCT_EVENT_RULE_ID" INTO v_rule;
                INSERT INTO "ADM_PRODUCT_EVENT_RULE_GL_LINES" ("PRODUCT_EVENT_RULE_ID", "RULE_CHARGE_ID", "JOURNAL_NO", "LINE_NO", "DEBIT_CREDIT_CODE",
                                                               "AMOUNT_CODE", "ACCOUNT_SOURCE_CODE", "ACCOUNT_ID", "DESCRIPTION_TEMPLATE", "IS_ACTIVE",
                                                               "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES (v_rule, NULL, 1, 10, 'D', 'TRANSFER_AMOUNT', 'BANK_ACCOUNT', NULL, 'Bank transfer received into our account', true, 'SYSTEM', now(), 1),
                       (v_rule, NULL, 1, 20, 'C', 'TRANSFER_AMOUNT', 'ACCOUNT', v_liab, 'Customer liability: bank transfer received', true, 'SYSTEM', now(), 1);
              END IF;

              INSERT INTO "ADM_PRODUCT_ACTIONS" ("PRODUCT_ID", "ACTION_CODE", "PRODUCT_EVENT_RULE_ID", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
              VALUES (v_product, 'COL_BANK_TRANSFER', v_rule, true, 'SYSTEM', now(), 1)
              ON CONFLICT ("ACTION_CODE") DO NOTHING;
            END $$;
            """;

        public const string Bpmn = """
            <?xml version="1.0" encoding="UTF-8"?>
            <bpmn:definitions xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL" xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI" xmlns:dc="http://www.omg.org/spec/DD/20100524/DC" xmlns:di="http://www.omg.org/spec/DD/20100524/DI" xmlns:finova="http://finova/workflow" id="Definitions_COLBT" targetNamespace="http://finova/workflow">
              <bpmn:process id="Process_COL_BANK_TRANSFER" name="Bank Transfer Approval" isExecutable="true" finova:variables="[{&#34;name&#34;:&#34;entity_id&#34;,&#34;type&#34;:&#34;Number&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;entity_ref&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;entity_type&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:false},{&#34;name&#34;:&#34;module_code&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:false}]">
                <bpmn:startEvent id="StartEvent_1" name="Saved" finova:stepCode="" finova:stepType="Start" finova:assignmentType="None" finova:assignee="" finova:route="" finova:routeParameters="[]" finova:actions="">
                  <bpmn:outgoing>Flow_Start</bpmn:outgoing>
                </bpmn:startEvent>
                <bpmn:userTask id="Task_Approve" name="Bank transfer approval" finova:stepCode="COL_BANK_TRANSFER_APPROVAL" finova:stepType="HumanTask" finova:assignmentType="Role" finova:assignee="COL_APPROVER" finova:route="collection-bank-transfer-approval" finova:routeParameters="[{&#34;name&#34;:&#34;repaymentTxnId&#34;,&#34;value&#34;:&#34;entity_id&#34;}]" finova:actions="CLAIM,ACCEPT,REJECT">
                  <bpmn:incoming>Flow_Start</bpmn:incoming>
                  <bpmn:outgoing>Flow_Approved</bpmn:outgoing>
                  <bpmn:outgoing>Flow_Rejected</bpmn:outgoing>
                </bpmn:userTask>
                <bpmn:endEvent id="EndEvent_1" name="End" finova:stepCode="" finova:stepType="End" finova:assignmentType="None" finova:assignee="" finova:route="" finova:routeParameters="[]" finova:actions="">
                  <bpmn:incoming>Flow_Approved</bpmn:incoming>
                  <bpmn:incoming>Flow_Rejected</bpmn:incoming>
                </bpmn:endEvent>
                <bpmn:sequenceFlow id="Flow_Start" name="" sourceRef="StartEvent_1" targetRef="Task_Approve" finova:outcome="" />
                <bpmn:sequenceFlow id="Flow_Approved" name="ACCEPT" sourceRef="Task_Approve" targetRef="EndEvent_1" finova:outcome="ACCEPT" />
                <bpmn:sequenceFlow id="Flow_Rejected" name="REJECT" sourceRef="Task_Approve" targetRef="EndEvent_1" finova:outcome="REJECT" />
              </bpmn:process>
              <bpmndi:BPMNDiagram id="BPMNDiagram_1">
                <bpmndi:BPMNPlane id="BPMNPlane_1" bpmnElement="Process_COL_BANK_TRANSFER">
                  <bpmndi:BPMNShape id="StartEvent_1_di" bpmnElement="StartEvent_1">
                    <dc:Bounds x="100" y="182" width="36" height="36" />
                  </bpmndi:BPMNShape>
                  <bpmndi:BPMNShape id="Task_Approve_di" bpmnElement="Task_Approve">
                    <dc:Bounds x="200" y="160" width="160" height="80" />
                  </bpmndi:BPMNShape>
                  <bpmndi:BPMNShape id="EndEvent_1_di" bpmnElement="EndEvent_1">
                    <dc:Bounds x="440" y="182" width="36" height="36" />
                  </bpmndi:BPMNShape>
                  <bpmndi:BPMNEdge id="Flow_Start_di" bpmnElement="Flow_Start">
                    <di:waypoint x="136" y="200" />
                    <di:waypoint x="200" y="200" />
                  </bpmndi:BPMNEdge>
                  <bpmndi:BPMNEdge id="Flow_Approved_di" bpmnElement="Flow_Approved">
                    <di:waypoint x="360" y="190" />
                    <di:waypoint x="440" y="195" />
                  </bpmndi:BPMNEdge>
                  <bpmndi:BPMNEdge id="Flow_Rejected_di" bpmnElement="Flow_Rejected">
                    <di:waypoint x="360" y="215" />
                    <di:waypoint x="440" y="205" />
                  </bpmndi:BPMNEdge>
                </bpmndi:BPMNPlane>
              </bpmndi:BPMNDiagram>
            </bpmn:definitions>
            """;

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_WORKFLOW_DEFINITIONS" WHERE "WORKFLOW_CODE" = 'COL_BANK_TRANSFER_APPROVAL';""");
            migrationBuilder.DropTable(name: "COL_REPAYMENT_DOCUMENTS");
            migrationBuilder.DropForeignKey(name: "FK_COL_REPAYMENT_TRANSACTIONS_TRS_BANK_ACCOUNTS", table: "COL_REPAYMENT_TRANSACTIONS");
            migrationBuilder.DropIndex(name: "IX_COL_REPAYMENT_TRANSACTIONS_DEPOSIT_ACCOUNT_ID", table: "COL_REPAYMENT_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "DEPOSIT_ACCOUNT_ID", table: "COL_REPAYMENT_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "WORKFLOW_INSTANCE_ID", table: "COL_REPAYMENT_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "APPROVED_BY", table: "COL_REPAYMENT_TRANSACTIONS");
            migrationBuilder.DropColumn(name: "APPROVED_AT", table: "COL_REPAYMENT_TRANSACTIONS");
        }
    }
}
