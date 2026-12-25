using System.Data;
using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain.Enums;
using AutomatedFinancialLedgerAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AutomatedFinancialLedgerAPI.Services;

public interface IReconciliationService
{
    Task<ReconciliationRunResponseDto> RunAsync(string userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReconciliationRunResponseDto>> GetRunsAsync(CancellationToken cancellationToken);
}

public sealed class ReconciliationService : IReconciliationService
{
    private readonly LedgerDbContext _db;

    public ReconciliationService(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<ReconciliationRunResponseDto> RunAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        var executionStrategy = _db.Database.CreateExecutionStrategy();
        return await executionStrategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

            var run = new Domain.Entities.ReconciliationRun
            {
                RequestedByUserId = userId,
                StartedAt = DateTime.UtcNow,
                Status = "Running"
            };
            _db.ReconciliationRuns.Add(run);
            await _db.SaveChangesAsync(cancellationToken);

            var accounts = await _db.Accounts
                .OrderBy(account => account.Id)
                .ToListAsync(cancellationToken);
            var postedEntries = await _db.LedgerEntries
                .Where(entry => entry.JournalEntry.Status == JournalStatus.Posted)
                .AsNoTracking()
                .GroupBy(entry => new { entry.AccountId, entry.EntryType })
                .Select(group => new
                {
                    group.Key.AccountId,
                    group.Key.EntryType,
                    Total = group.Sum(entry => entry.Amount)
                })
                .ToListAsync(cancellationToken);

            foreach (var account in accounts)
            {
                var debitTotal = postedEntries
                    .Where(item => item.AccountId == account.Id && item.EntryType == LedgerEntryType.Debit)
                    .Select(item => item.Total)
                    .FirstOrDefault();
                var creditTotal = postedEntries
                    .Where(item => item.AccountId == account.Id && item.EntryType == LedgerEntryType.Credit)
                    .Select(item => item.Total)
                    .FirstOrDefault();
                var calculated = account.NormalBalance == NormalBalance.Debit
                    ? debitTotal - creditTotal
                    : creditTotal - debitTotal;
                var difference = calculated - account.CurrentBalance;

                run.Results.Add(new Domain.Entities.ReconciliationResult
                {
                    AccountId = account.Id,
                    CalculatedBalance = calculated,
                    StoredBalance = account.CurrentBalance,
                    Difference = difference,
                    IsConsistent = Math.Abs(difference) <= 0.0001m
                });
            }

            run.AccountCount = run.Results.Count;
            run.MismatchCount = run.Results.Count(result => !result.IsConsistent);
            run.Status = "Completed";
            run.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Map(run);
        });
    }

    public async Task<IReadOnlyList<ReconciliationRunResponseDto>> GetRunsAsync(
        CancellationToken cancellationToken)
        => await _db.ReconciliationRuns
            .Include(run => run.Results)
            .AsNoTracking()
            .OrderByDescending(run => run.StartedAt)
            .Select(run => new ReconciliationRunResponseDto
            {
                Id = run.Id,
                Status = run.Status,
                StartedAt = run.StartedAt,
                CompletedAt = run.CompletedAt,
                AccountCount = run.AccountCount,
                MismatchCount = run.MismatchCount,
                Results = run.Results
                    .OrderBy(result => result.AccountId)
                    .Select(result => new ReconciliationResultDto
                    {
                        AccountId = result.AccountId,
                        CalculatedBalance = result.CalculatedBalance,
                        StoredBalance = result.StoredBalance,
                        Difference = result.Difference,
                        IsConsistent = result.IsConsistent
                    })
                    .ToArray()
            })
            .ToListAsync(cancellationToken);

    private static ReconciliationRunResponseDto Map(Domain.Entities.ReconciliationRun run) => new()
    {
        Id = run.Id,
        Status = run.Status,
        StartedAt = run.StartedAt,
        CompletedAt = run.CompletedAt,
        AccountCount = run.AccountCount,
        MismatchCount = run.MismatchCount,
        Results = run.Results
            .OrderBy(result => result.AccountId)
            .Select(result => new ReconciliationResultDto
            {
                AccountId = result.AccountId,
                CalculatedBalance = result.CalculatedBalance,
                StoredBalance = result.StoredBalance,
                Difference = result.Difference,
                IsConsistent = result.IsConsistent
            })
            .ToArray()
    };
}
