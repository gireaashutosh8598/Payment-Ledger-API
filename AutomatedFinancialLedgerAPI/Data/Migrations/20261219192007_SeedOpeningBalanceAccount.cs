using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutomatedFinancialLedgerAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeedOpeningBalanceAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Accounts",
                columns: new[] { "Id", "AccountNumber", "Category", "CreatedAt", "CreatedByUserId", "Currency", "CurrentBalance", "Description", "Name", "NormalBalance", "OpeningBalance", "Status", "Type", "UpdatedAt" },
                values: new object[] { 1, "9999", 5, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "SYSTEM", "USD", 0m, "System balancing account for opening balances.", "Opening Balance Equity", 2, 0m, 1, 3, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Accounts",
                keyColumn: "Id",
                keyValue: 1);
        }
    }
}
