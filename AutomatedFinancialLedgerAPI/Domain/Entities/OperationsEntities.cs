using AutomatedFinancialLedgerAPI.Domain.Enums;

namespace AutomatedFinancialLedgerAPI.Domain.Entities;

public sealed class ReconciliationRun
{
    public int Id { get; set; }
    public string RequestedByUserId { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string Status { get; set; } = "Running";
    public int AccountCount { get; set; }
    public int MismatchCount { get; set; }
    public string? FailureReason { get; set; }

    public AppUser RequestedByUser { get; set; } = null!;
    public ICollection<ReconciliationResult> Results { get; set; } = new List<ReconciliationResult>();
}

public sealed class ReconciliationResult
{
    public int Id { get; set; }
    public int ReconciliationRunId { get; set; }
    public int AccountId { get; set; }
    public decimal CalculatedBalance { get; set; }
    public decimal StoredBalance { get; set; }
    public decimal Difference { get; set; }
    public bool IsConsistent { get; set; }

    public ReconciliationRun ReconciliationRun { get; set; } = null!;
    public Account Account { get; set; } = null!;
}

public sealed class AnomalyRule
{
    public int Id { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal? AmountThreshold { get; set; }
    public int? WindowMinutes { get; set; }
    public int? MaxAttempts { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class AnomalyFlag
{
    public int Id { get; set; }
    public int? PaymentId { get; set; }
    public int? LedgerTransactionId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public AnomalySeverity Severity { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
    public string? ResolvedByUserId { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public Payment? Payment { get; set; }
    public LedgerTransaction? LedgerTransaction { get; set; }
    public AppUser? ResolvedByUser { get; set; }
}
