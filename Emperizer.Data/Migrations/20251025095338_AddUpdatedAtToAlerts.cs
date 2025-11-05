using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Emperizer.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUpdatedAtToAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Alerts",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Alerts");
        }
    }
}
