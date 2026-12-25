using AutomatedFinancialLedgerAPI.Domain.Enums;

namespace AutomatedFinancialLedgerAPI.Domain.Entities;

public sealed class Payment
{
    public int Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public int SourceAccountId { get; set; }
    public int DestinationAccountId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public PaymentStatus Status { get; set; } = PaymentStatus.Initiated;
    public string RequestedByUserId { get; set; } = string.Empty;
    public string? FailureCode { get; set; }
    public string? FailureReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ValidatedAt { get; set; }
    public DateTime? PostedAt { get; set; }

    public Account SourceAccount { get; set; } = null!;
    public Account DestinationAccount { get; set; } = null!;
    public AppUser RequestedByUser { get; set; } = null!;
    public LedgerTransaction? LedgerTransaction { get; set; }
}

public sealed class IdempotencyRecord
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string EndpointScope { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public IdempotencyStatus Status { get; set; } = IdempotencyStatus.Processing;
    public int? PaymentId { get; set; }
    public int ResponseStatusCode { get; set; }
    public string? ResponseBodyJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(1);
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public AppUser User { get; set; } = null!;
    public Payment? Payment { get; set; }
}
