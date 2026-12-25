using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain;
using AutomatedFinancialLedgerAPI.Domain.Entities;
using AutomatedFinancialLedgerAPI.Domain.Enums;
using AutomatedFinancialLedgerAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AutomatedFinancialLedgerAPI.Services;

public interface IAnomalyDetectionService
{
    Task EvaluateAsync(Payment payment, int ledgerTransactionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AnomalyFlagResponseDto>> GetFlagsAsync(CancellationToken cancellationToken);
}

public sealed class AnomalyDetectionService : IAnomalyDetectionService
{
    private readonly LedgerDbContext _db;

    public AnomalyDetectionService(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task EvaluateAsync(
        Payment payment,
        int ledgerTransactionId,
        CancellationToken cancellationToken)
    {
        var rules = await _db.AnomalyRules
            .Where(rule => rule.IsEnabled)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        foreach (var rule in rules)
        {
            var reason = rule.RuleCode switch
            {
                "LARGE_TRANSFER" when rule.AmountThreshold.HasValue && FinancialRules.IsLargeTransfer(payment.Amount, rule.AmountThreshold.Value)
                    => $"Transfer amount {payment.Amount:0.0000} exceeds the configured threshold of {rule.AmountThreshold.Value:0.0000}.",
                "RAPID_REPEATED_ATTEMPTS" when rule.WindowMinutes.HasValue && rule.MaxAttempts.HasValue &&
                    FinancialRules.HasExceededAttemptLimit(
                        await CountRecentPaymentsAsync(payment, rule.WindowMinutes.Value, cancellationToken),
                        rule.MaxAttempts.Value)
                    => $"At least {rule.MaxAttempts.Value} payment attempts occurred within {rule.WindowMinutes.Value} minutes.",
                _ => null
            };

            if (reason is null)
                continue;

            var alreadyFlagged = await _db.AnomalyFlags.AnyAsync(flag =>
                flag.PaymentId == payment.Id && flag.RuleCode == rule.RuleCode,
                cancellationToken);
            if (alreadyFlagged)
                continue;

            _db.AnomalyFlags.Add(new AnomalyFlag
            {
                PaymentId = payment.Id,
                LedgerTransactionId = ledgerTransactionId,
                RuleCode = rule.RuleCode,
                Severity = rule.RuleCode == "LARGE_TRANSFER"
                    ? AnomalySeverity.High
                    : AnomalySeverity.Medium,
                Reason = reason,
                DetectedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AnomalyFlagResponseDto>> GetFlagsAsync(
        CancellationToken cancellationToken)
        => await _db.AnomalyFlags
            .AsNoTracking()
            .OrderByDescending(flag => flag.DetectedAt)
            .Select(flag => new AnomalyFlagResponseDto
            {
                Id = flag.Id,
                PaymentId = flag.PaymentId,
                LedgerTransactionId = flag.LedgerTransactionId,
                RuleCode = flag.RuleCode,
                Severity = flag.Severity.ToString(),
                Reason = flag.Reason,
                DetectedAt = flag.DetectedAt,
                ResolvedAt = flag.ResolvedAt
            })
            .ToListAsync(cancellationToken);

    private Task<int> CountRecentPaymentsAsync(
        Payment payment,
        int windowMinutes,
        CancellationToken cancellationToken)
    {
        var threshold = payment.CreatedAt.AddMinutes(-windowMinutes);
        return _db.Payments.CountAsync(candidate =>
            candidate.RequestedByUserId == payment.RequestedByUserId &&
            candidate.SourceAccountId == payment.SourceAccountId &&
            candidate.CreatedAt >= threshold &&
            candidate.CreatedAt <= payment.CreatedAt,
            cancellationToken);
    }
}
