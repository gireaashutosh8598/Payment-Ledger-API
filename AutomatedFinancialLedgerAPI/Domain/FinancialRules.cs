using AutomatedFinancialLedgerAPI.Domain.Enums;

namespace AutomatedFinancialLedgerAPI.Domain;

public readonly record struct JournalLine(LedgerEntryType EntryType, decimal Amount);

public static class FinancialRules
{
    public static NormalBalance GetNormalBalance(AccountType accountType)
        => accountType is AccountType.Asset or AccountType.Expense
            ? NormalBalance.Debit
            : NormalBalance.Credit;

    public static (decimal Debits, decimal Credits) CalculateTotals(IEnumerable<JournalLine> lines)
    {
        var debits = lines.Where(line => line.EntryType == LedgerEntryType.Debit).Sum(line => line.Amount);
        var credits = lines.Where(line => line.EntryType == LedgerEntryType.Credit).Sum(line => line.Amount);
        return (debits, credits);
    }

    public static bool IsBalanced(IEnumerable<JournalLine> lines)
    {
        var (debits, credits) = CalculateTotals(lines);
        return debits > 0 && debits == credits;
    }

    public static bool IsLargeTransfer(decimal amount, decimal threshold)
        => threshold > 0 && amount > threshold;

    public static bool HasExceededAttemptLimit(int attemptsIncludingCurrent, int maximumAttempts)
        => maximumAttempts > 0 && attemptsIncludingCurrent >= maximumAttempts;
}
