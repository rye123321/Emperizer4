using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Emperizer.Data.Migrations
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Alerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Symbol = table.Column<string>(type: "TEXT", nullable: false),
                    Direction = table.Column<string>(type: "TEXT", nullable: false),
                    AlertPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                    TargetPrice = table.Column<decimal>(type: "TEXT", nullable: false),
                    PhantomStop = table.Column<decimal>(type: "TEXT", nullable: false),
                    State = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alerts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConfigGlobals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    AllocationPct = table.Column<decimal>(type: "TEXT", nullable: false),
                    MaxUnitsPerTrade = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxOpenRisk = table.Column<decimal>(type: "TEXT", nullable: false),
                    BufferPips = table.Column<decimal>(type: "TEXT", nullable: false),
                    DebounceTicks = table.Column<int>(type: "INTEGER", nullable: false),
                    Trail1Pct = table.Column<decimal>(type: "TEXT", nullable: false),
                    Trail2Pct = table.Column<decimal>(type: "TEXT", nullable: false),
                    SwingMethod = table.Column<string>(type: "TEXT", nullable: false),
                    SwingParamsJson = table.Column<string>(type: "TEXT", nullable: false),
                    ConfigVersion = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConfigGlobals", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Instruments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    InternalSymbol = table.Column<string>(type: "TEXT", nullable: false),
                    BrokerSymbol = table.Column<string>(type: "TEXT", nullable: false),
                    Active = table.Column<bool>(type: "INTEGER", nullable: false),
                    PriceDecimals = table.Column<int>(type: "INTEGER", nullable: false),
                    PipSize = table.Column<decimal>(type: "TEXT", nullable: false),
                    TickSize = table.Column<decimal>(type: "TEXT", nullable: false),
                    LotStep = table.Column<int>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Instruments", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Instruments_InternalSymbol",
                table: "Instruments",
                column: "InternalSymbol",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Alerts");

            migrationBuilder.DropTable(
                name: "ConfigGlobals");

            migrationBuilder.DropTable(
                name: "Instruments");
        }
    }
}
