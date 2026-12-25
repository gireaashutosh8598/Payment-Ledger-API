namespace AutomatedFinancialLedgerAPI.Domain.Enums;

public enum AccountType
{
    Asset = 1,
    Liability = 2,
    Equity = 3,
    Revenue = 4,
    Expense = 5
}

public enum AccountCategory
{
    CurrentAsset = 1,
    FixedAsset = 2,
    CurrentLiability = 3,
    LongTermLiability = 4,
    OwnersEquity = 5,
    OperatingRevenue = 6,
    NonOperatingRevenue = 7,
    OperatingExpense = 8,
    NonOperatingExpense = 9,
    Contra = 10
}

public enum NormalBalance
{
    Debit = 1,
    Credit = 2
}

public enum AccountStatus
{
    Active = 1,
    Suspended = 2,
    Closed = 3
}

public enum AccountAccessLevel
{
    Owner = 1,
    Transact = 2,
    ReadOnly = 3
}

public enum PaymentStatus
{
    Initiated = 1,
    Validated = 2,
    Posted = 3,
    Failed = 4,
    Reversed = 5
}

public enum LedgerTransactionType
{
    Transfer = 1,
    Adjustment = 2,
    Reversal = 3,
    OpeningBalance = 4
}

public enum LedgerTransactionStatus
{
    Pending = 1,
    Posted = 2,
    Reversed = 3,
    Failed = 4
}

public enum LedgerEntryType
{
    Debit = 1,
    Credit = 2
}

public enum JournalStatus
{
    Pending = 1,
    Posted = 2,
    Reversed = 3,
    Failed = 4
}

public enum IdempotencyStatus
{
    Processing = 1,
    Completed = 2,
    Failed = 3
}

public enum AnomalySeverity
{
    Low = 1,
    Medium = 2,
    High = 3
}
