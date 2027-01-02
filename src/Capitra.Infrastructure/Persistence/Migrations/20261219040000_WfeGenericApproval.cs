using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The generic approval (agreed with Ahmed, 19 Dec 2026, Previews 42b, 42c, 42e): WFE_APPROVAL_TYPES (an action that needs a second user, its
    /// approver role and whether the maker picks the approver) and the Inbox workflow APPROVAL (one Approve step whose assignee "$approver" is set
    /// when each request starts: the picked user, else the type's role). The modules add their approval types next.
    /// </summary>
    public partial class WfeGenericApproval : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WFE_APPROVAL_TYPES",
                columns: table => new
                {
                    APPROVAL_TYPE_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MODULE_CODE = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    TYPE_CODE = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TYPE_NAME = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IS_REQUIRED = table.Column<bool>(type: "boolean", nullable: false),
                    IS_ALWAYS = table.Column<bool>(type: "boolean", nullable: false),
                    APPROVER_ROLE = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IS_MAKER_PICKS = table.Column<bool>(type: "boolean", nullable: false),
                    IS_DOCUMENT_NEEDED = table.Column<bool>(type: "boolean", nullable: false),
                    SORT_ORDER = table.Column<int>(type: "integer", nullable: false),
                    PENDING_JSON = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PENDING_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PENDING_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_WFE_APPROVAL_TYPES", x => x.APPROVAL_TYPE_ID));
            migrationBuilder.CreateIndex(name: "UQ_WFE_APPROVAL_TYPES_TYPE_CODE", table: "WFE_APPROVAL_TYPES", column: "TYPE_CODE", unique: true);

            migrationBuilder.Sql($"""
                INSERT INTO "WFE_WORKFLOW_DEFINITIONS"
                    ("WORKFLOW_CODE", "WORKFLOW_NAME", "VERSION_NO", "DEFINITION_STATUS", "BPMN_XML", "DESCRIPTION", "IS_ACTIVE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
                VALUES ('APPROVAL', 'Approval', '1', 'released', '{ApprovalBpmn.Replace("'", "''", StringComparison.Ordinal)}',
                        'The generic approval: an action that needs a second user goes to the approval type''s role, or to the user the maker picked; the maker never approves it.',
                        TRUE, 'SYSTEM', now(), 0)
                ON CONFLICT ("WORKFLOW_CODE") DO NOTHING;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "WFE_WORKFLOW_DEFINITIONS" WHERE "WORKFLOW_CODE" = 'APPROVAL';""");
            migrationBuilder.DropTable(name: "WFE_APPROVAL_TYPES");
        }

        public const string ApprovalBpmn = """
            <?xml version="1.0" encoding="UTF-8"?>
            <bpmn:definitions xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:bpmn="http://www.omg.org/spec/BPMN/20100524/MODEL" xmlns:bpmndi="http://www.omg.org/spec/BPMN/20100524/DI" xmlns:dc="http://www.omg.org/spec/DD/20100524/DC" xmlns:di="http://www.omg.org/spec/DD/20100524/DI" xmlns:finova="http://finova/workflow" id="Definitions_APPROVAL" targetNamespace="http://finova/workflow">
              <bpmn:process id="Process_APPROVAL" name="Approval" isExecutable="true" finova:variables="[{&#34;name&#34;:&#34;entity_id&#34;,&#34;type&#34;:&#34;Number&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;entity_ref&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;entity_type&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:false},{&#34;name&#34;:&#34;approval_type&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:true},{&#34;name&#34;:&#34;amount&#34;,&#34;type&#34;:&#34;Decimal&#34;,&#34;required&#34;:false},{&#34;name&#34;:&#34;module_code&#34;,&#34;type&#34;:&#34;String&#34;,&#34;required&#34;:false}]">
                <bpmn:startEvent id="StartEvent_1" name="Asked" finova:stepCode="" finova:stepType="Start" finova:assignmentType="None" finova:assignee="" finova:route="" finova:routeParameters="[]" finova:actions="">
                  <bpmn:outgoing>Flow_1</bpmn:outgoing>
                </bpmn:startEvent>
                <bpmn:userTask id="Task_Approve" name="Approve" finova:stepCode="APPROVE" finova:stepType="HumanTask" finova:assignmentType="Role" finova:assignee="$approver" finova:route="" finova:routeParameters="[]" finova:actions="CLAIM,ACCEPT,REJECT">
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
                <bpmndi:BPMNPlane id="BPMNPlane_1" bpmnElement="Process_APPROVAL">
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
