using AutomatedFinancialLedgerAPI.Domain.Enums;

namespace AutomatedFinancialLedgerAPI.Domain.Entities;

public sealed class LedgerTransaction
{
    public int Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public LedgerTransactionType Type { get; set; }
    public LedgerTransactionStatus Status { get; set; } = LedgerTransactionStatus.Pending;
    public string Description { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; } = DateTime.UtcNow;
    public string CreatedByUserId { get; set; } = string.Empty;
    public int? PaymentId { get; set; }
    public int? ReversalOfTransactionId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PostedAt { get; set; }

    public Payment? Payment { get; set; }
    public LedgerTransaction? ReversalOfTransaction { get; set; }
    public JournalEntry? JournalEntry { get; set; }
}

public sealed class JournalEntry
{
    public int Id { get; set; }
    public int LedgerTransactionId { get; set; }
    public string JournalNumber { get; set; } = string.Empty;
    public JournalStatus Status { get; set; } = JournalStatus.Pending;
    public decimal TotalDebits { get; set; }
    public decimal TotalCredits { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PostedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public LedgerTransaction LedgerTransaction { get; set; } = null!;
    public ICollection<LedgerEntry> Entries { get; set; } = new List<LedgerEntry>();
}

public sealed class LedgerEntry
{
    public int Id { get; set; }
    public int JournalEntryId { get; set; }
    public int AccountId { get; set; }
    public LedgerEntryType EntryType { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public int LineNumber { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public JournalEntry JournalEntry { get; set; } = null!;
    public Account Account { get; set; } = null!;
}
