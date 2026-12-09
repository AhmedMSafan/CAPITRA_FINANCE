using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The customer form redesign (Ahmed, 9 Dec 2026): an individual's details read from both sides of the national ID card (nationality,
    /// ID expiry, gender, religion, marital status, occupation, address, governorate) and a company's business activity. An individual's
    /// legal structure is INDIVIDUAL.
    /// </summary>
    public partial class CustomerPersonDetails : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "ADDRESS_LINE", table: "CRM_CLIENTS", type: "character varying(300)", maxLength: 300, nullable: true);
            migrationBuilder.AddColumn<string>(name: "BUSINESS_ACTIVITY", table: "CRM_CLIENTS", type: "character varying(200)", maxLength: 200, nullable: true);
            migrationBuilder.AddColumn<string>(name: "GENDER", table: "CRM_CLIENTS", type: "character varying(10)", maxLength: 10, nullable: true);
            migrationBuilder.AddColumn<string>(name: "GOVERNORATE", table: "CRM_CLIENTS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(name: "MARITAL_STATUS", table: "CRM_CLIENTS", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "NATIONALITY", table: "CRM_CLIENTS", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(name: "OCCUPATION", table: "CRM_CLIENTS", type: "character varying(150)", maxLength: 150, nullable: true);
            migrationBuilder.AddColumn<string>(name: "RELIGION", table: "CRM_CLIENTS", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "ID_EXPIRY_DATE", table: "CRM_CLIENTS", type: "date", nullable: true);
            // an individual has no legal structure of a company (Ahmed, 9 Dec 2026)
            migrationBuilder.Sql("""UPDATE "CRM_CLIENTS" SET "LEGAL_STRUCTURE" = 'INDIVIDUAL' WHERE upper("CLIENT_TYPE") = 'INDIVIDUAL';""");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ADDRESS_LINE", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "BUSINESS_ACTIVITY", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "GENDER", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "GOVERNORATE", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "MARITAL_STATUS", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "NATIONALITY", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "OCCUPATION", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "RELIGION", table: "CRM_CLIENTS");
            migrationBuilder.DropColumn(name: "ID_EXPIRY_DATE", table: "CRM_CLIENTS");
        }
    }
}
