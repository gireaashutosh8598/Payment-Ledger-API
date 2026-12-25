using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain.Enums;
using AutomatedFinancialLedgerAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AutomatedFinancialLedgerAPI.Services;

public interface ILedgerService
{
    Task<LedgerTransactionResponseDto?> GetTransactionAsync(
        int id,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<LedgerEntryResponseDto>> GetEntriesAsync(
        IReadOnlyCollection<int>? accountIds,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}

public sealed class LedgerService : ILedgerService
{
    private readonly LedgerDbContext _db;

    public LedgerService(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<LedgerTransactionResponseDto?> GetTransactionAsync(
        int id,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var query = _db.LedgerTransactions
            .Include(item => item.JournalEntry)
            .ThenInclude(journal => journal!.Entries)
            .ThenInclude(entry => entry.Account)
            .AsNoTracking()
            .Where(item => item.Id == id);

        if (!isAdmin)
        {
            query = query.Where(item => item.JournalEntry!.Entries.Any(entry =>
                entry.Account.Members.Any(member => member.UserId == userId)));
        }

        var transaction = await query.SingleOrDefaultAsync(cancellationToken);

        if (transaction is null)
            return null;

        var journal = transaction.JournalEntry;
        return new LedgerTransactionResponseDto
        {
            Id = transaction.Id,
            Reference = transaction.Reference,
            Type = transaction.Type.ToString(),
            Status = transaction.Status.ToString(),
            Description = transaction.Description,
            TransactionDate = transaction.TransactionDate,
            PostedAt = transaction.PostedAt,
            TotalDebits = journal?.TotalDebits ?? 0,
            TotalCredits = journal?.TotalCredits ?? 0,
            Entries = journal?.Entries
                .OrderBy(entry => entry.LineNumber)
                .Select(entry => MapEntry(entry, transaction))
                .ToArray() ?? Array.Empty<LedgerEntryResponseDto>()
        };
    }

    public async Task<IReadOnlyList<LedgerEntryResponseDto>> GetEntriesAsync(
        IReadOnlyCollection<int>? accountIds,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.LedgerEntries
            .Where(entry => entry.JournalEntry.Status == JournalStatus.Posted);

        if (accountIds is not null)
            query = query.Where(entry => accountIds.Contains(entry.AccountId));

        return await query
            .OrderByDescending(entry => entry.JournalEntry.PostedAt)
            .ThenByDescending(entry => entry.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(entry => new LedgerEntryResponseDto
            {
                Id = entry.Id,
                JournalEntryId = entry.JournalEntryId,
                LedgerTransactionId = entry.JournalEntry.LedgerTransactionId,
                TransactionReference = entry.JournalEntry.LedgerTransaction.Reference,
                AccountId = entry.AccountId,
                AccountNumber = entry.Account.AccountNumber,
                EntryType = entry.EntryType.ToString(),
                Amount = entry.Amount,
                Currency = entry.Currency,
                PostedAt = entry.JournalEntry.PostedAt!.Value
            })
            .ToListAsync(cancellationToken);
    }

    private static LedgerEntryResponseDto MapEntry(
        Domain.Entities.LedgerEntry entry,
        Domain.Entities.LedgerTransaction transaction)
        => new()
        {
            Id = entry.Id,
            JournalEntryId = entry.JournalEntryId,
            LedgerTransactionId = transaction.Id,
            TransactionReference = transaction.Reference,
            AccountId = entry.AccountId,
            AccountNumber = entry.Account.AccountNumber,
            EntryType = entry.EntryType.ToString(),
            Amount = entry.Amount,
            Currency = entry.Currency,
            PostedAt = transaction.PostedAt ?? entry.CreatedAt
        };
}
