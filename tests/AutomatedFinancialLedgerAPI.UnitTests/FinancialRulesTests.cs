using AutomatedFinancialLedgerAPI.Domain;
using AutomatedFinancialLedgerAPI.Domain.Enums;
using Xunit;

namespace AutomatedFinancialLedgerAPI.UnitTests;

public sealed class FinancialRulesTests
{
    [Fact]
    public void Asset_accounts_have_debit_normal_balance()
        => Assert.Equal(NormalBalance.Debit, FinancialRules.GetNormalBalance(AccountType.Asset));

    [Fact]
    public void Liability_accounts_have_credit_normal_balance()
        => Assert.Equal(NormalBalance.Credit, FinancialRules.GetNormalBalance(AccountType.Liability));

    [Fact]
    public void Journal_is_balanced_only_when_debits_equal_credits()
    {
        var balanced = new[]
        {
            new JournalLine(LedgerEntryType.Debit, 125.50m),
            new JournalLine(LedgerEntryType.Credit, 125.50m)
        };
        var unbalanced = balanced.Append(new JournalLine(LedgerEntryType.Debit, 1m));

        Assert.True(FinancialRules.IsBalanced(balanced));
        Assert.False(FinancialRules.IsBalanced(unbalanced));
        Assert.False(FinancialRules.IsBalanced(Array.Empty<JournalLine>()));
    }

    [Fact]
    public void Anomaly_rules_flag_threshold_and_attempt_limit_boundaries()
    {
        Assert.True(FinancialRules.IsLargeTransfer(10_000.01m, 10_000m));
        Assert.False(FinancialRules.IsLargeTransfer(10_000m, 10_000m));
        Assert.True(FinancialRules.HasExceededAttemptLimit(3, 3));
        Assert.False(FinancialRules.HasExceededAttemptLimit(2, 3));
    }
}
