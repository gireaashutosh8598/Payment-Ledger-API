using System.ComponentModel.DataAnnotations;
using AutomatedFinancialLedgerAPI.Domain.Enums;

namespace AutomatedFinancialLedgerAPI.DTOs;

public sealed class CreateAccountDto
{
    [Required, MaxLength(30)]
    public string AccountNumber { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Required]
    public AccountType Type { get; set; }

    [Required]
    public AccountCategory Category { get; set; }

    [Required, RegularExpression("^[A-Za-z]{3}$")]
    public string Currency { get; set; } = "USD";

    [Range(0, double.MaxValue)]
    public decimal OpeningBalance { get; set; }

    [MaxLength(32)]
    public string? OwnerUserId { get; set; }
}

public sealed class AccountResponseDto
{
    public int Id { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AccountType Type { get; set; }
    public AccountCategory Category { get; set; }
    public NormalBalance NormalBalance { get; set; }
    public string Currency { get; set; } = string.Empty;
    public AccountStatus Status { get; set; }
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class AccountBalanceResponseDto
{
    public int AccountId { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal Balance { get; set; }
    public DateTime AsOf { get; set; }
}

public sealed class AccountTransactionDto
{
    public int LedgerEntryId { get; set; }
    public int LedgerTransactionId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string EntryType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateTime PostedAt { get; set; }
}
