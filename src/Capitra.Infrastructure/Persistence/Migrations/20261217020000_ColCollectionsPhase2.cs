using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Collections Phase 2 (Ahmed, 17 Dec 2026, Previews 10, 11 and 12): COL_SETTLEMENTS and the Inbox workflow COL_SETTLEMENT_APPROVAL
    /// (one step, role Collections supervisor, opened on the customer collection page); COL_LEGAL_CASES, COL_LEGAL_HEARINGS, COL_LEGAL_FEES and
    /// COL_LEGAL_FEE_PAYMENTS; the lists COL_LKP_LAWYERS and COL_LKP_LEGAL_CASE_TYPES (first values: the legal department; returned cheque,
    /// breach of contract, trust receipt); COL_COLLECTION_CONTACTS.REMINDER_CODE for the automatic email reminders of End of Day.
    /// </summary>
    public partial class ColCollectionsPhase2 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "COL_SETTLEMENTS",
                columns: table => new
                {
                    SETTLEMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    PROPOSED_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PAY_BY_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PAID_IN_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PRINCIPAL_DUE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PRINCIPAL_WAIVE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    INTEREST_DUE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    INTEREST_WAIVE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LATE_FEE_DUE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LATE_FEE_WAIVE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CHARGES_DUE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CHARGES_WAIVE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SETTLEMENT_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    WAIVE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    STATUS_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    WORKFLOW_INSTANCE_ID = table.Column<long>(type: "bigint", nullable: true),
                    DECIDED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DECIDED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DECISION_COMMENT = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PAID_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    WAIVED_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CLOSED_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    PAYMENT_GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    WAIVER_GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_SETTLEMENTS", x => x.SETTLEMENT_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_SETTLEMENTS_LOAN_ID", table: "COL_SETTLEMENTS", column: "LOAN_ID");
            migrationBuilder.CreateTable(
                name: "COL_LEGAL_CASES",
                columns: table => new
                {
                    LEGAL_CASE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    CASE_TYPE_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    LAWYER_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    REASON = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SENT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    SENT_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    STAGE_CODE = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    CASE_NUMBER = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    COURT_NAME = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FILED_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    AMOUNT_CLAIMED = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    NEXT_HEARING_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    CLOSED_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_LEGAL_CASES", x => x.LEGAL_CASE_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_LEGAL_CASES_LOAN_ID", table: "COL_LEGAL_CASES", column: "LOAN_ID");
            migrationBuilder.CreateTable(
                name: "COL_LEGAL_HEARINGS",
                columns: table => new
                {
                    HEARING_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LEGAL_CASE_ID = table.Column<long>(type: "bigint", nullable: false),
                    HEARING_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    OUTCOME = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    NEXT_HEARING_DATE = table.Column<DateOnly>(type: "date", nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_LEGAL_HEARINGS", x => x.HEARING_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_LEGAL_HEARINGS_LEGAL_CASE_ID", table: "COL_LEGAL_HEARINGS", column: "LEGAL_CASE_ID");
            migrationBuilder.CreateTable(
                name: "COL_LEGAL_FEES",
                columns: table => new
                {
                    FEE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LEGAL_CASE_ID = table.Column<long>(type: "bigint", nullable: false),
                    LOAN_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    FEE_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    FEE_NAME = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CHARGED_TO_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    PAID_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PAID_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_LEGAL_FEES", x => x.FEE_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_LEGAL_FEES_CLIENT_ID", table: "COL_LEGAL_FEES", column: "CLIENT_ID");
            migrationBuilder.CreateIndex(name: "IX_COL_LEGAL_FEES_LEGAL_CASE_ID", table: "COL_LEGAL_FEES", column: "LEGAL_CASE_ID");
            migrationBuilder.CreateTable(
                name: "COL_LEGAL_FEE_PAYMENTS",
                columns: table => new
                {
                    FEE_PAYMENT_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FEE_ID = table.Column<long>(type: "bigint", nullable: false),
                    CLIENT_ID = table.Column<long>(type: "bigint", nullable: false),
                    REPAYMENT_SOURCE_ID = table.Column<long>(type: "bigint", nullable: false),
                    REPAYMENT_TXN_ID = table.Column<long>(type: "bigint", nullable: false),
                    PAYMENT_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    PAYMENT_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_LEGAL_FEE_PAYMENTS", x => x.FEE_PAYMENT_ID));
            migrationBuilder.CreateIndex(name: "IX_COL_LEGAL_FEE_PAYMENTS_FEE_ID", table: "COL_LEGAL_FEE_PAYMENTS", column: "FEE_ID");
            migrationBuilder.CreateTable(
                name: "COL_LKP_LAWYERS",
                columns: table => new
                {
                    CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false),
                    NAME_AR = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NAME_EN = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DISPLAY_ORDER = table.Column<int>(type: "integer", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_LKP_LAWYERS", x => x.CODE));
            migrationBuilder.CreateTable(
                name: "COL_LKP_LEGAL_CASE_TYPES",
                columns: table => new
                {
                    CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false),
                    NAME_AR = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NAME_EN = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DISPLAY_ORDER = table.Column<int>(type: "integer", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_COL_LKP_LEGAL_CASE_TYPES", x => x.CODE));
            migrationBuilder.AddColumn<string>(name: "REMINDER_CODE", table: "COL_COLLECTION_CONTACTS", type: "character varying(10)", maxLength: 10, nullable: true);

            migrationBuilder.Sql("""
                INSERT INTO "COL_LKP_LEGAL_CASE_TYPES" ("CODE", "NAME_EN", "NAME_AR", "DISPLAY_ORDER", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES ('RETURNED_CHEQUE', 'Returned cheque', 'شيك مرتد', 10, TRUE, 'SYSTEM', now(), 1),
                       ('BREACH_OF_CONTRACT', 'Breach of contract', 'إخلال بالعقد', 20, TRUE, 'SYSTEM', now(), 1),
                       ('TRUST_RECEIPT', 'Trust receipt', 'إيصال أمانة', 30, TRUE, 'SYSTEM', now(), 1)
                ON CONFLICT ("CODE") DO NOTHING;
                INSERT INTO "COL_LKP_LAWYERS" ("CODE", "NAME_EN", "NAME_AR", "DISPLAY_ORDER", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES ('LEGAL_DEPARTMENT', 'Legal department', 'الإدارة القانونية', 10, TRUE, 'SYSTEM', now(), 1)
                ON CONFLICT ("CODE") DO NOTHING;
                """);

            migrationBuilder.Sql($"""
                INSERT INTO "WFE_WORKFLOW_DEFINITIONS"
                    ("WORKFLOW_CODE", "WORKFLOW_NAME", "VERSION_NO", "DEFINITION_STATUS", "BPMN_XML", "DESCRIPTION", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES ('COL_SETTLEMENT_APPROVAL', 'Settlement Approval', '1', 'released', '{SettlementApprovalBpmn.Replace("'", "''", StringComparison.Ordinal)}',
                        'A settlement of an overdue finance proposed by a collector is approved or rejected by a Collections supervisor (never the user who proposed it).',
                        TRUE, 'SYSTEM', now(), 0)
                ON CONFLICT ("WORKFLOW_CODE") DO NOTHING;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_WORKFLOW_DEFINITIONS" WHERE "WORKFLOW_CODE" = 'COL_SETTLEMENT_APPROVAL';""");
            migrationBuilder.DropColumn(name: "REMINDER_CODE", table: "COL_COLLECTION_CONTACTS");
            migrationBuilder.DropTable(name: "COL_SETTLEMENTS");
            migrationBuilder.DropTable(name: "COL_LEGAL_CASES");
            migrationBuilder.DropTable(name: "COL_LEGAL_HEARINGS");
            migrationBuilder.DropTable(name: "COL_LEGAL_FEES");
            migrationBuilder.DropTable(name: "COL_LEGAL_FEE_PAYMENTS");
            migrationBuilder.DropTable(name: "COL_LKP_LAWYERS");
            migrationBuilder.DropTable(name: "COL_LKP_LEGAL_CASE_TYPES");
        }

        public const string SettlementApprovalBpmn = """
            <?xml version="1.0" encoding="UTF-8"?>
            <bpmn:definitions xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL" xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI" xmlns:dc="http://www.omg.org/spec/DD/20100524/DC" xmlns:di="http://www.omg.org/spec/DD/20100524/DI" xmlns:finova="http://finova/workflow" id="Definitions_COL_SETTLEMENT" targetNamespace="http://finova/workflow">
              <bpmn:process id="Process_COL_SETTLEMENT" name="Settlement Approval" isExecutable="true" finova:variables="[{&#34;name&#34;:&#34;entity_id&#34;,&#34;type&#34;:&#34;Number&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;entity_ref&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;entity_type&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:false},{&#34;name&#34;:&#34;settlement_id&#34;,&#34;type&#34;:&#34;Number&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;amount&#34;,&#34;type&#34;:&#34;Decimal&#34;,&#34;required&#34;:false},{&#34;name&#34;:&#34;module_code&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:false}]">
                <bpmn:startEvent id="StartEvent_1" name="Proposed" finova:stepCode="" finova:stepType="Start" finova:assignmentType="None" finova:assignee="" finova:route="" finova:routeParameters="[]" finova:actions="">
                  <bpmn:outgoing>Flow_1</bpmn:outgoing>
                </bpmn:startEvent>
                <bpmn:userTask id="Task_Approve" name="Approve settlement" finova:stepCode="COL_SETTLEMENT_APPROVE" finova:stepType="HumanTask" finova:assignmentType="Role" finova:assignee="Collections supervisor" finova:route="collection-case" finova:routeParameters="[{&#34;name&#34;:&#34;loanId&#34;,&#34;value&#34;:&#34;entity_id&#34;}]" finova:actions="CLAIM,ACCEPT,REJECT">
                  <bpmn:incoming>Flow_1</bpmn:incoming>
                  <bpmn:outgoing>Flow_Approved</bpmn:outgoing>
                  <bpmn:outgoing>Flow_Rejected</bpmn:outgoing>
                </bpmn:userTask>
                <bpmn:endEvent id="EndEvent_1" name="End" finova:stepCode="" finova:stepType="End" finova:assignmentType="None" finova:assignee="" finova:route="" finova:routeParameters="[]" finova:actions="">
                  <bpmn:incoming>Flow_Approved</bpmn:incoming>
                  <bpmn:incoming>Flow_Rejected</bpmn:incoming>
                </bpmn:endEvent>
                <bpmn:sequenceFlow id="Flow_1" name="" sourceRef="StartEvent_1" targetRef="Task_Approve" finova:outcome="" />
                <bpmn:sequenceFlow id="Flow_Approved" name="ACCEPT" sourceRef="Task_Approve" targetRef="EndEvent_1" finova:outcome="ACCEPT" />
                <bpmn:sequenceFlow id="Flow_Rejected" name="REJECT" sourceRef="Task_Approve" targetRef="EndEvent_1" finova:outcome="REJECT" />
              </bpmn:process>
              <bpmndi:BPMNDiagram id="BPMNDiagram_1">
                <bpmndi:BPMNPlane id="BPMNPlane_1" bpmnElement="Process_COL_SETTLEMENT">
                  <bpmndi:BPMNShape id="StartEvent_1_di" bpmnElement="StartEvent_1">
                    <dc:Bounds x="152" y="182" width="36" height="36" />
                  </bpmndi:BPMNShape>
                  <bpmndi:BPMNShape id="Task_Approve_di" bpmnElement="Task_Approve">
                    <dc:Bounds x="250" y="160" width="140" height="80" />
                  </bpmndi:BPMNShape>
                  <bpmndi:BPMNShape id="EndEvent_1_di" bpmnElement="EndEvent_1">
                    <dc:Bounds x="472" y="182" width="36" height="36" />
                  </bpmndi:BPMNShape>
                  <bpmndi:BPMNEdge id="Flow_1_di" bpmnElement="Flow_1">
                    <di:waypoint x="188" y="200" />
                    <di:waypoint x="250" y="200" />
                  </bpmndi:BPMNEdge>
                  <bpmndi:BPMNEdge id="Flow_Approved_di" bpmnElement="Flow_Approved">
                    <di:waypoint x="390" y="200" />
                    <di:waypoint x="472" y="200" />
                  </bpmndi:BPMNEdge>
                  <bpmndi:BPMNEdge id="Flow_Rejected_di" bpmnElement="Flow_Rejected">
                    <di:waypoint x="320" y="240" />
                    <di:waypoint x="320" y="290" />
                    <di:waypoint x="490" y="290" />
                    <di:waypoint x="490" y="218" />
                  </bpmndi:BPMNEdge>
                </bpmndi:BPMNPlane>
              </bpmndi:BPMNDiagram>
            </bpmn:definitions>
            """;
    }
}
