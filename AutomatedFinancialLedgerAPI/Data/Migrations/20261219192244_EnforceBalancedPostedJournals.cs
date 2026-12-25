using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutomatedFinancialLedgerAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnforceBalancedPostedJournals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE TRIGGER [dbo].[TR_JournalEntries_ValidatePostedBalance]
ON [dbo].[JournalEntries]
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS
    (
        SELECT 1
        FROM inserted AS i
        WHERE i.[Status] = 2
          AND
          (
              (SELECT COUNT(1)
               FROM [dbo].[LedgerEntries] AS debitEntry
               WHERE debitEntry.[JournalEntryId] = i.[Id]
                 AND debitEntry.[EntryType] = 1) = 0
              OR
              (SELECT COUNT(1)
               FROM [dbo].[LedgerEntries] AS creditEntry
               WHERE creditEntry.[JournalEntryId] = i.[Id]
                 AND creditEntry.[EntryType] = 2) = 0
              OR ABS(i.[TotalDebits] - i.[TotalCredits]) > 0.0000
              OR ABS(i.[TotalDebits] -
                  COALESCE((SELECT SUM(entryAmount.[Amount])
                            FROM [dbo].[LedgerEntries] AS entryAmount
                            WHERE entryAmount.[JournalEntryId] = i.[Id]
                              AND entryAmount.[EntryType] = 1), 0)) > 0.0000
              OR ABS(i.[TotalCredits] -
                  COALESCE((SELECT SUM(entryAmount.[Amount])
                            FROM [dbo].[LedgerEntries] AS entryAmount
                            WHERE entryAmount.[JournalEntryId] = i.[Id]
                              AND entryAmount.[EntryType] = 2), 0)) > 0.0000
          )
    )
    BEGIN
        THROW 50001, 'Posted journal entries must contain balanced debit and credit lines.', 1;
    END;
END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[TR_JournalEntries_ValidatePostedBalance]', N'TR') IS NOT NULL
    DROP TRIGGER [dbo].[TR_JournalEntries_ValidatePostedBalance];");
        }
    }
}
