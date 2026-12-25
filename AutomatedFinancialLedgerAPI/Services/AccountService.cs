using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain;
using AutomatedFinancialLedgerAPI.Domain.Entities;
using AutomatedFinancialLedgerAPI.Domain.Enums;
using AutomatedFinancialLedgerAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace AutomatedFinancialLedgerAPI.Services;

public interface IAccountService
{
    Task<AccountResponseDto> CreateAsync(CreateAccountDto request, string userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AccountResponseDto>> GetVisibleAccountsAsync(string userId, bool isAdmin, CancellationToken cancellationToken);
    Task<AccountResponseDto?> GetAsync(int accountId, string userId, bool isAdmin, CancellationToken cancellationToken);
    Task<AccountBalanceResponseDto?> GetBalanceAsync(int accountId, string userId, bool isAdmin, CancellationToken cancellationToken);
    Task<IReadOnlyList<AccountTransactionDto>?> GetTransactionsAsync(int accountId, string userId, bool isAdmin, CancellationToken cancellationToken);
    Task DeactivateAsync(int accountId, CancellationToken cancellationToken);
    Task<bool> CanTransactAsync(int accountId, string userId, bool isAdmin, CancellationToken cancellationToken);
}

public sealed class AccountService : IAccountService
{
    private readonly LedgerDbContext _db;

    public AccountService(LedgerDbContext db)
    {
        _db = db;
    }

    public async Task<AccountResponseDto> CreateAsync(
        CreateAccountDto request,
        string userId,
        CancellationToken cancellationToken)
    {
        var accountNumber = request.AccountNumber.Trim();
        if (await _db.Accounts.AnyAsync(account => account.AccountNumber == accountNumber, cancellationToken))
            throw new InvalidOperationException("Account number is already in use.");

        var ownerId = string.IsNullOrWhiteSpace(request.OwnerUserId)
            ? userId
            : request.OwnerUserId.Trim();

        if (!await _db.Users.AnyAsync(user => user.Id == ownerId && user.IsActive, cancellationToken))
            throw new KeyNotFoundException("Owner user was not found.");

        var executionStrategy = _db.Database.CreateExecutionStrategy();
        return await executionStrategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var account = new Account
                {
                    AccountNumber = accountNumber,
                    Name = request.Name.Trim(),
                    Description = request.Description?.Trim(),
                    Type = request.Type,
                    Category = request.Category,
                    NormalBalance = FinancialRules.GetNormalBalance(request.Type),
                    Currency = request.Currency.ToUpperInvariant(),
                    Status = AccountStatus.Active,
                    OpeningBalance = request.OpeningBalance,
                    CurrentBalance = 0,
                    CreatedByUserId = userId
                };

                account.Members.Add(new AccountMember
                {
                    UserId = ownerId,
                    AccessLevel = AccountAccessLevel.Owner
                });

                _db.Accounts.Add(account);
                await _db.SaveChangesAsync(cancellationToken);

                if (request.OpeningBalance > 0)
                    await PostOpeningBalanceAsync(account, request.OpeningBalance, cancellationToken);

                await transaction.CommitAsync(cancellationToken);
                return Map(account);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }

    private async Task PostOpeningBalanceAsync(
        Account account,
        decimal amount,
        CancellationToken cancellationToken)
    {
        var systemAccount = await _db.Accounts
            .SingleAsync(candidate => candidate.Id == 1, cancellationToken);

        if (account.Id == systemAccount.Id)
            throw new InvalidOperationException("The system opening-balance account cannot be funded directly.");

        var now = DateTime.UtcNow;
        var accountEntryType = account.NormalBalance == NormalBalance.Debit
            ? LedgerEntryType.Debit
            : LedgerEntryType.Credit;
        var systemEntryType = accountEntryType == LedgerEntryType.Debit
            ? LedgerEntryType.Credit
            : LedgerEntryType.Debit;

        var ledgerTransaction = new LedgerTransaction
        {
            Reference = $"OPEN-{Guid.NewGuid():N}"[..40],
            Type = LedgerTransactionType.OpeningBalance,
            Status = LedgerTransactionStatus.Pending,
            Description = $"Opening balance for {account.AccountNumber}",
            TransactionDate = now,
            CreatedByUserId = account.CreatedByUserId,
            CreatedAt = now,
            UpdatedAt = now,
            PostedAt = now
        };
        var journal = new JournalEntry
        {
            JournalNumber = $"JRN-{Guid.NewGuid():N}"[..40],
            Status = JournalStatus.Pending,
            TotalDebits = amount,
            TotalCredits = amount,
            CreatedAt = now,
            LedgerTransaction = ledgerTransaction
        };
        ledgerTransaction.JournalEntry = journal;
        journal.Entries.Add(new LedgerEntry
        {
            Account = account,
            EntryType = accountEntryType,
            Amount = amount,
            Currency = account.Currency,
            LineNumber = 1,
            CreatedAt = now
        });
        journal.Entries.Add(new LedgerEntry
        {
            Account = systemAccount,
            EntryType = systemEntryType,
            Amount = amount,
            Currency = account.Currency,
            LineNumber = 2,
            CreatedAt = now
        });

        ApplyBalanceEffect(account, accountEntryType, amount);
        ApplyBalanceEffect(systemAccount, systemEntryType, amount);
        _db.JournalEntries.Add(journal);
        await _db.SaveChangesAsync(cancellationToken);

        ledgerTransaction.Status = LedgerTransactionStatus.Posted;
        ledgerTransaction.PostedAt = now;
        journal.Status = JournalStatus.Posted;
        journal.PostedAt = now;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static void ApplyBalanceEffect(Account account, LedgerEntryType entryType, decimal amount)
    {
        var increasesBalance = account.NormalBalance == NormalBalance.Debit
            ? entryType == LedgerEntryType.Debit
            : entryType == LedgerEntryType.Credit;
        account.CurrentBalance += increasesBalance ? amount : -amount;
        account.UpdatedAt = DateTime.UtcNow;
    }

    public async Task<IReadOnlyList<AccountResponseDto>> GetVisibleAccountsAsync(
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var query = _db.Accounts.AsNoTracking().AsQueryable();
        if (!isAdmin)
        {
            query = query.Where(account => account.Members.Any(member => member.UserId == userId));
        }

        var accounts = await query
            .OrderBy(account => account.AccountNumber)
            .ToListAsync(cancellationToken);

        return accounts.Select(Map).ToArray();
    }

    public async Task<AccountResponseDto?> GetAsync(
        int accountId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var account = await GetVisibleAccountQuery(accountId, userId, isAdmin)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        return account is null ? null : Map(account);
    }

    public async Task<AccountBalanceResponseDto?> GetBalanceAsync(
        int accountId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var account = await GetVisibleAccountQuery(accountId, userId, isAdmin)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
        return account is null
            ? null
            : new AccountBalanceResponseDto
            {
                AccountId = account.Id,
                Currency = account.Currency,
                Balance = account.CurrentBalance,
                AsOf = account.UpdatedAt
            };
    }

    public async Task<IReadOnlyList<AccountTransactionDto>?> GetTransactionsAsync(
        int accountId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        if (!await GetVisibleAccountQuery(accountId, userId, isAdmin).AnyAsync(cancellationToken))
            return null;

        return await _db.LedgerEntries
            .Where(entry => entry.AccountId == accountId && entry.JournalEntry.Status == JournalStatus.Posted)
            .OrderByDescending(entry => entry.JournalEntry.PostedAt)
            .Select(entry => new AccountTransactionDto
            {
                LedgerEntryId = entry.Id,
                LedgerTransactionId = entry.JournalEntry.LedgerTransactionId,
                Reference = entry.JournalEntry.LedgerTransaction.Reference,
                EntryType = entry.EntryType.ToString(),
                Amount = entry.Amount,
                Currency = entry.Currency,
                PostedAt = entry.JournalEntry.PostedAt!.Value
            })
            .ToListAsync(cancellationToken);
    }

    public async Task DeactivateAsync(int accountId, CancellationToken cancellationToken)
    {
        var account = await _db.Accounts.SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken)
            ?? throw new KeyNotFoundException("Account was not found.");

        if (account.Status == AccountStatus.Closed)
            throw new InvalidOperationException("Closed accounts cannot be changed.");

        account.Status = AccountStatus.Suspended;
        account.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> CanTransactAsync(
        int accountId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
        => isAdmin
            ? _db.Accounts.AnyAsync(account => account.Id == accountId && account.Status == AccountStatus.Active, cancellationToken)
            : _db.Accounts.AnyAsync(account =>
                account.Id == accountId &&
                account.Status == AccountStatus.Active &&
                account.Members.Any(member => member.UserId == userId &&
                    (member.AccessLevel == AccountAccessLevel.Owner || member.AccessLevel == AccountAccessLevel.Transact)),
                cancellationToken);

    private IQueryable<Account> GetVisibleAccountQuery(int accountId, string userId, bool isAdmin)
    {
        var query = _db.Accounts.Where(account => account.Id == accountId);
        return isAdmin
            ? query
            : query.Where(account => account.Members.Any(member => member.UserId == userId));
    }

    private static AccountResponseDto Map(Account account) => new()
    {
        Id = account.Id,
        AccountNumber = account.AccountNumber,
        Name = account.Name,
        Description = account.Description,
        Type = account.Type,
        Category = account.Category,
        NormalBalance = account.NormalBalance,
        Currency = account.Currency,
        Status = account.Status,
        Balance = account.CurrentBalance,
        CreatedAt = account.CreatedAt
    };

}
