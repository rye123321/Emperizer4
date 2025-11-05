using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Emperizer.Data.Migrations
{
    public partial class Config_06_SymbolUnique_NoCase : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // --- Normalize & de-duplicate BEFORE creating the unique index ---

            // Normalize symbol text (you can choose LOWER if you prefer)
            migrationBuilder.Sql(@"UPDATE Alerts SET Symbol = UPPER(Symbol);");

            // Keep only the newest alert per symbol (by Id); delete older duplicates
            migrationBuilder.Sql(@"
                DELETE FROM Alerts
                WHERE Id NOT IN (
                    SELECT MAX(Id) FROM Alerts GROUP BY Symbol
                );
            ");

            // Optional: make UIStates.Key case-insensitive too
            migrationBuilder.AlterColumn<string>(
                name: "Key",
                table: "UIStates",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                collation: "NOCASE",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 64);

            // Make Alerts.Symbol case-insensitive and constrained
            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "Alerts",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                collation: "NOCASE",
                oldClrType: typeof(string),
                oldType: "TEXT");

            // Optional hardening: defaults/lengths
            migrationBuilder.AlterColumn<string>(
                name: "State",
                table: "Alerts",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "New",
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "Alerts",
                type: "TEXT",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP",
                oldClrType: typeof(DateTime),
                oldType: "TEXT");

            // Enforce "one alert per symbol"
            migrationBuilder.CreateIndex(
                name: "IX_Alerts_Symbol",
                table: "Alerts",
                column: "Symbol",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Alerts_Symbol",
                table: "Alerts");

            migrationBuilder.AlterColumn<string>(
                name: "Key",
                table: "UIStates",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 64,
                oldCollation: "NOCASE");

            migrationBuilder.AlterColumn<string>(
                name: "Symbol",
                table: "Alerts",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 32,
                oldCollation: "NOCASE");

            migrationBuilder.AlterColumn<string>(
                name: "State",
                table: "Alerts",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 32,
                oldDefaultValue: "New");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAt",
                table: "Alerts",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "TEXT",
                oldDefaultValueSql: "CURRENT_TIMESTAMP");
        }
    }
}
