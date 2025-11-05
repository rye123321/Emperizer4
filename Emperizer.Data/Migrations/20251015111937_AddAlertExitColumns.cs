using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Emperizer.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAlertExitColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ExitPrice",
                table: "Alerts",
                type: "TEXT",
                precision: 18,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExitReason",
                table: "Alerts",
                type: "TEXT",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExitedAt",
                table: "Alerts",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExitPrice",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ExitReason",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ExitedAt",
                table: "Alerts");
        }
    }
}
