namespace AutomatedFinancialLedgerAPI.DTOs;

public sealed class ReconciliationRunResponseDto
{
    public int Id { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int AccountCount { get; set; }
    public int MismatchCount { get; set; }
    public IReadOnlyList<ReconciliationResultDto> Results { get; set; } = Array.Empty<ReconciliationResultDto>();
}

public sealed class ReconciliationResultDto
{
    public int AccountId { get; set; }
    public decimal CalculatedBalance { get; set; }
    public decimal StoredBalance { get; set; }
    public decimal Difference { get; set; }
    public bool IsConsistent { get; set; }
}

public sealed class AnomalyFlagResponseDto
{
    public int Id { get; set; }
    public int? PaymentId { get; set; }
    public int? LedgerTransactionId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTime DetectedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
