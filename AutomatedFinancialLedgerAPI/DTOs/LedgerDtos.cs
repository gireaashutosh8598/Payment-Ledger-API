namespace AutomatedFinancialLedgerAPI.DTOs;

public sealed class LedgerEntryResponseDto
{
    public int Id { get; set; }
    public int JournalEntryId { get; set; }
    public int LedgerTransactionId { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public int AccountId { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string EntryType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateTime PostedAt { get; set; }
}

public sealed class LedgerTransactionResponseDto
{
    public int Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public DateTime? PostedAt { get; set; }
    public decimal TotalDebits { get; set; }
    public decimal TotalCredits { get; set; }
    public IReadOnlyList<LedgerEntryResponseDto> Entries { get; set; } = Array.Empty<LedgerEntryResponseDto>();
}
