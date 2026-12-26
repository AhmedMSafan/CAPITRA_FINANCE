using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capitra.Infrastructure.Persistence.Migrations
{
    /// <summary>Pay &amp; reschedule (Ahmed, 15 Dec 2026): RESCHEDULED_ON on finances, the day the new schedule starts.</summary>
    public partial class LndReschedule : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.AddColumn<DateOnly>(name: "RESCHEDULED_ON", table: "LND_LOANS", type: "date", nullable: true);

        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.DropColumn(name: "RESCHEDULED_ON", table: "LND_LOANS");
    }
}
