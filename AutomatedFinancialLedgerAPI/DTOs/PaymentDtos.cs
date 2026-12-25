using System.ComponentModel.DataAnnotations;

namespace AutomatedFinancialLedgerAPI.DTOs;

public sealed class TransferRequestDto
{
    [Range(1, int.MaxValue)]
    public int SourceAccountId { get; set; }

    [Range(1, int.MaxValue)]
    public int DestinationAccountId { get; set; }

    [Range(typeof(decimal), "0.0001", "79228162514264337593543950335")]
    public decimal Amount { get; set; }

    [Required, RegularExpression("^[A-Za-z]{3}$")]
    public string Currency { get; set; } = "USD";

    [Required, MaxLength(500)]
    public string Description { get; set; } = string.Empty;
}

public sealed class PaymentResponseDto
{
    public int Id { get; set; }
    public string Reference { get; set; } = string.Empty;
    public int SourceAccountId { get; set; }
    public int DestinationAccountId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? LedgerTransactionId { get; set; }
    public int? JournalEntryId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PostedAt { get; set; }
    public bool IdempotentReplay { get; set; }
}
