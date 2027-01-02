using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Limit fees (agreed with Ahmed, 11 Dec 2026): a facility's yearly fee % on its whole limit or its unused part, accrued every day by
    /// the night batch (TRS_FACILITY_FEE_ACCRUALS) to 510102 Facility Charges and each bank's Accrued Facility Fees Payable account.
    /// </summary>
    public partial class TrsLimitFees : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "FEES_PAYABLE_GL_CODE", table: "TRS_BANKS", type: "character varying(80)", maxLength: 80, nullable: true);
            migrationBuilder.AddColumn<decimal>(name: "LIMIT_FEE_PCT", table: "TRS_CREDIT_FACILITIES", type: "numeric(9,6)", precision: 9, scale: 6, nullable: true);
            migrationBuilder.AddColumn<string>(name: "LIMIT_FEE_BASE_CODE", table: "TRS_CREDIT_FACILITIES", type: "character varying(20)", maxLength: 20, nullable: true);

            migrationBuilder.CreateTable(
                name: "TRS_FACILITY_FEE_ACCRUALS",
                columns: table => new
                {
                    FEE_ACCRUAL_ID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FACILITY_ID = table.Column<long>(type: "bigint", nullable: false),
                    ACCRUAL_DATE = table.Column<DateOnly>(type: "date", nullable: false),
                    FEE_BASE_CODE = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BASE_AMOUNT = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    FEE_PCT = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    DAY_BASIS_CODE = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FEE_AMOUNT = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GL_TRAN_SET_ID = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CREATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CREATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UPDATED_BY = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UPDATED_AT = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ROW_VERSION = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRS_FACILITY_FEE_ACCRUALS", x => x.FEE_ACCRUAL_ID);
                    table.ForeignKey(
                        name: "FK_TRS_FACILITY_FEE_ACCRUALS_TRS_CREDIT_FACILITIES",
                        column: x => x.FACILITY_ID,
                        principalTable: "TRS_CREDIT_FACILITIES",
                        principalColumn: "FACILITY_ID",
                        onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "UQ_TRS_FACILITY_FEE_ACCRUALS_FACILITY_ID_ACCRUAL_DATE", table: "TRS_FACILITY_FEE_ACCRUALS",
                columns: ["FACILITY_ID", "ACCRUAL_DATE"], unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "TRS_FACILITY_FEE_ACCRUALS");
            migrationBuilder.DropColumn(name: "FEES_PAYABLE_GL_CODE", table: "TRS_BANKS");
            migrationBuilder.DropColumn(name: "LIMIT_FEE_PCT", table: "TRS_CREDIT_FACILITIES");
            migrationBuilder.DropColumn(name: "LIMIT_FEE_BASE_CODE", table: "TRS_CREDIT_FACILITIES");
        }
    }
}
