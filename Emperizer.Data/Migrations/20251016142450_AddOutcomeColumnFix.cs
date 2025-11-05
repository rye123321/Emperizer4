// File: Emperizer.Data/Migrations/YYYYMMDDHHMMSS_AddOutcomeColumnFix.cs
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Emperizer.Data.Migrations;

public partial class AddOutcomeColumnFix : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Outcome",
            table: "Alerts",
            type: "TEXT",   // SQLite
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Outcome",
            table: "Alerts");
    }
}

