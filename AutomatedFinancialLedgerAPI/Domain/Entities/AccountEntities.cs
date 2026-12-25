using AutomatedFinancialLedgerAPI.Domain.Enums;

namespace AutomatedFinancialLedgerAPI.Domain.Entities;

public sealed class Account
{
    public int Id { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public AccountType Type { get; set; }
    public AccountCategory Category { get; set; }
    public NormalBalance NormalBalance { get; set; }
    public string Currency { get; set; } = "USD";
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public decimal OpeningBalance { get; set; }
    public decimal CurrentBalance { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<AccountMember> Members { get; set; } = new List<AccountMember>();
    public ICollection<LedgerEntry> LedgerEntries { get; set; } = new List<LedgerEntry>();
}

public sealed class AccountMember
{
    public int AccountId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AccountAccessLevel AccessLevel { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Account Account { get; set; } = null!;
    public AppUser User { get; set; } = null!;
}
