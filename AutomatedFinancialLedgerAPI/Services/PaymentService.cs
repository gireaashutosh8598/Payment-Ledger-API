using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AutomatedFinancialLedgerAPI.Application.Exceptions;
using AutomatedFinancialLedgerAPI.Data;
using AutomatedFinancialLedgerAPI.Domain.Entities;
using AutomatedFinancialLedgerAPI.Domain.Enums;
using AutomatedFinancialLedgerAPI.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AutomatedFinancialLedgerAPI.Services;

public interface IPaymentService
{
    Task<PaymentResponseDto> TransferAsync(
        TransferRequestDto request,
        string userId,
        bool isAdmin,
        string idempotencyKey,
        CancellationToken cancellationToken);

    Task<PaymentResponseDto?> GetAsync(
        int paymentId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentResponseDto>> GetListAsync(
        string userId,
        bool isAdmin,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<PaymentResponseDto> ReverseAsync(
        int paymentId,
        string userId,
        CancellationToken cancellationToken);
}

public sealed class PaymentService : IPaymentService
{
    private const string TransferScope = "payments.transfer";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly LedgerDbContext _db;
    private readonly IAccountService _accountService;
    private readonly IAnomalyDetectionService _anomalyDetection;

    public PaymentService(
        LedgerDbContext db,
        IAccountService accountService,
        IAnomalyDetectionService anomalyDetection)
    {
        _db = db;
        _accountService = accountService;
        _anomalyDetection = anomalyDetection;
    }

    public async Task<PaymentResponseDto> TransferAsync(
        TransferRequestDto request,
        string userId,
        bool isAdmin,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new ArgumentException("The Idempotency-Key header is required.");

        if (idempotencyKey.Length > 200)
            throw new ArgumentException("The Idempotency-Key header must not exceed 200 characters.");

        var requestHash = ComputeRequestHash(request);
        var executionStrategy = _db.Database.CreateExecutionStrategy();

        try
        {
            return await executionStrategy.ExecuteAsync(async () =>
                await TransferInTransactionAsync(request, userId, isAdmin, idempotencyKey, requestHash, cancellationToken));
        }
        catch (DbUpdateException exception) when (IsIdempotencyConstraintViolation(exception))
        {
            _db.ChangeTracker.Clear();
            var existing = await _db.IdempotencyRecords
                .AsNoTracking()
                .SingleOrDefaultAsync(record =>
                    record.UserId == userId &&
                    record.EndpointScope == TransferScope &&
                    record.Key == idempotencyKey,
                    cancellationToken);

            return ReplayOrReject(existing, requestHash);
        }
    }

    public async Task<PaymentResponseDto?> GetAsync(
        int paymentId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var query = _db.Payments
            .Include(payment => payment.LedgerTransaction)
            .ThenInclude(transaction => transaction!.JournalEntry)
            .AsNoTracking()
            .Where(payment => payment.Id == paymentId);

        if (!isAdmin)
        {
            query = query.Where(payment =>
                payment.RequestedByUserId == userId ||
                payment.SourceAccount.Members.Any(member => member.UserId == userId) ||
                payment.DestinationAccount.Members.Any(member => member.UserId == userId));
        }

        var payment = await query.SingleOrDefaultAsync(cancellationToken);
        return payment is null ? null : Map(payment);
    }

    public async Task<IReadOnlyList<PaymentResponseDto>> GetListAsync(
        string userId,
        bool isAdmin,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Payments
            .Include(payment => payment.LedgerTransaction)
            .ThenInclude(transaction => transaction!.JournalEntry)
            .AsNoTracking()
            .AsQueryable();

        if (!isAdmin)
        {
            query = query.Where(payment =>
                payment.RequestedByUserId == userId ||
                payment.SourceAccount.Members.Any(member => member.UserId == userId) ||
                payment.DestinationAccount.Members.Any(member => member.UserId == userId));
        }

        var payments = await query
            .OrderByDescending(payment => payment.CreatedAt)
            .ThenByDescending(payment => payment.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return payments.Select(Map).ToArray();
    }

    public async Task<PaymentResponseDto> ReverseAsync(
        int paymentId,
        string userId,
        CancellationToken cancellationToken)
    {
        var executionStrategy = _db.Database.CreateExecutionStrategy();
        return await executionStrategy.ExecuteAsync(async () =>
            await ReverseInTransactionAsync(paymentId, userId, cancellationToken));
    }

    private async Task<PaymentResponseDto> ReverseInTransactionAsync(
        int paymentId,
        string userId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var original = await _db.Payments
            .Include(payment => payment.LedgerTransaction)
            .ThenInclude(ledgerTransaction => ledgerTransaction!.JournalEntry)
            .SingleOrDefaultAsync(payment => payment.Id == paymentId, cancellationToken)
            ?? throw new KeyNotFoundException("Payment was not found.");

        if (original.Status == PaymentStatus.Reversed && original.LedgerTransaction is not null)
        {
            var existingReversal = await _db.LedgerTransactions
                .Include(item => item.Payment)
                .SingleOrDefaultAsync(item =>
                    item.ReversalOfTransactionId == original.LedgerTransaction.Id,
                    cancellationToken);
            if (existingReversal?.Payment is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Map(existingReversal.Payment);
            }

            throw new ConflictException("The payment is already reversed.");
        }

        if (original.Status != PaymentStatus.Posted || original.LedgerTransaction is null)
            throw new InvalidOperationException("Only posted payments can be reversed.");

        var reversalRequest = new TransferRequestDto
        {
            SourceAccountId = original.DestinationAccountId,
            DestinationAccountId = original.SourceAccountId,
            Amount = original.Amount,
            Currency = original.Currency,
            Description = $"Reversal of {original.Reference}"
        };
        var reversalKey = $"payment-reversal-{original.Id}";
        var reversal = await TransferInTransactionAsync(
            reversalRequest,
            userId,
            true,
            reversalKey,
            ComputeRequestHash(reversalRequest),
            cancellationToken,
            transaction);

        var reversalTransaction = await _db.LedgerTransactions
            .SingleAsync(item => item.Id == reversal.LedgerTransactionId, cancellationToken);
        reversalTransaction.ReversalOfTransactionId = original.LedgerTransaction.Id;
        original.Status = PaymentStatus.Reversed;
        original.UpdatedAt = DateTime.UtcNow;
        original.LedgerTransaction.Status = LedgerTransactionStatus.Reversed;
        original.LedgerTransaction.UpdatedAt = DateTime.UtcNow;
        if (original.LedgerTransaction.JournalEntry is not null)
            original.LedgerTransaction.JournalEntry.Status = JournalStatus.Reversed;

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return reversal;
    }

    private async Task<PaymentResponseDto> TransferInTransactionAsync(
        TransferRequestDto request,
        string userId,
        bool isAdmin,
        string idempotencyKey,
        string requestHash,
        CancellationToken cancellationToken,
        IDbContextTransaction? existingTransaction = null)
    {
        var ownsTransaction = existingTransaction is null;
        var transaction = existingTransaction ?? await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var existing = await _db.IdempotencyRecords
                .SingleOrDefaultAsync(record =>
                    record.UserId == userId &&
                    record.EndpointScope == TransferScope &&
                    record.Key == idempotencyKey,
                    cancellationToken);

            if (existing is not null)
            {
                var replay = ReplayOrReject(existing, requestHash);
                if (ownsTransaction)
                    await transaction.RollbackAsync(cancellationToken);
                return replay;
            }

            var idempotencyRecord = new IdempotencyRecord
            {
                UserId = userId,
                EndpointScope = TransferScope,
                Key = idempotencyKey,
                RequestHash = requestHash,
                Status = IdempotencyStatus.Processing,
                ExpiresAt = DateTime.UtcNow.AddDays(1)
            };
            _db.IdempotencyRecords.Add(idempotencyRecord);
            await _db.SaveChangesAsync(cancellationToken);

            var accountIds = new[] { request.SourceAccountId, request.DestinationAccountId }
            .Distinct()
            .OrderBy(id => id)
            .ToArray();
            var accounts = await _db.Accounts
            .Where(account => accountIds.Contains(account.Id))
            .OrderBy(account => account.Id)
            .ToListAsync(cancellationToken);

            if (accounts.Count != 2)
                throw new KeyNotFoundException("Both transfer accounts must exist.");

            var source = accounts.Single(account => account.Id == request.SourceAccountId);
            var destination = accounts.Single(account => account.Id == request.DestinationAccountId);

            if (!isAdmin && !await _accountService.CanTransactAsync(
                source.Id, userId, false, cancellationToken))
                throw new UnauthorizedAccessException("You cannot transact from the source account.");

            ValidateTransfer(request, source, destination);

            if (source.CurrentBalance < request.Amount)
                throw new InsufficientFundsException("The source account has insufficient available balance.");

            var now = DateTime.UtcNow;
            var payment = new Payment
        {
            Reference = GenerateReference("PAY"),
            SourceAccountId = source.Id,
            DestinationAccountId = destination.Id,
            Amount = request.Amount,
            Currency = request.Currency.ToUpperInvariant(),
            Status = PaymentStatus.Initiated,
            RequestedByUserId = userId,
            CreatedAt = now,
            UpdatedAt = now
        };
            _db.Payments.Add(payment);
            await _db.SaveChangesAsync(cancellationToken);

            var ledgerTransaction = new LedgerTransaction
        {
            Reference = GenerateReference("TXN"),
            Type = LedgerTransactionType.Transfer,
            Status = LedgerTransactionStatus.Pending,
            Description = request.Description.Trim(),
            TransactionDate = now,
            CreatedByUserId = userId,
            PaymentId = payment.Id,
            CreatedAt = now,
            UpdatedAt = now
        };
            var journal = new JournalEntry
        {
            JournalNumber = GenerateReference("JRN"),
            Status = JournalStatus.Pending,
            CreatedAt = now,
            LedgerTransaction = ledgerTransaction
        };

            var sourceEntryType = source.NormalBalance == NormalBalance.Credit
            ? LedgerEntryType.Debit
            : LedgerEntryType.Credit;
            var destinationEntryType = sourceEntryType == LedgerEntryType.Debit
            ? LedgerEntryType.Credit
            : LedgerEntryType.Debit;

            journal.Entries.Add(new LedgerEntry
        {
            Account = source,
            EntryType = sourceEntryType,
            Amount = request.Amount,
            Currency = request.Currency.ToUpperInvariant(),
            LineNumber = 1,
            CreatedAt = now
        });
            journal.Entries.Add(new LedgerEntry
        {
            Account = destination,
            EntryType = destinationEntryType,
            Amount = request.Amount,
            Currency = request.Currency.ToUpperInvariant(),
            LineNumber = 2,
            CreatedAt = now
        });
            journal.TotalDebits = journal.Entries
            .Where(entry => entry.EntryType == LedgerEntryType.Debit)
            .Sum(entry => entry.Amount);
            journal.TotalCredits = journal.Entries
            .Where(entry => entry.EntryType == LedgerEntryType.Credit)
            .Sum(entry => entry.Amount);

            if (journal.TotalDebits != journal.TotalCredits)
                throw new InvalidOperationException("A journal must have equal debit and credit totals.");

            ledgerTransaction.JournalEntry = journal;

            ApplyBalanceEffect(source, sourceEntryType, request.Amount);
            ApplyBalanceEffect(destination, destinationEntryType, request.Amount);

            payment.LedgerTransaction = ledgerTransaction;
            _db.JournalEntries.Add(journal);
            await _db.SaveChangesAsync(cancellationToken);

            payment.Status = PaymentStatus.Posted;
            payment.ValidatedAt = now;
            payment.PostedAt = now;
            payment.UpdatedAt = now;
            ledgerTransaction.Status = LedgerTransactionStatus.Posted;
            ledgerTransaction.PostedAt = now;
            ledgerTransaction.UpdatedAt = now;
            journal.Status = JournalStatus.Posted;
            journal.PostedAt = now;
            await _db.SaveChangesAsync(cancellationToken);

            await _anomalyDetection.EvaluateAsync(payment, ledgerTransaction.Id, cancellationToken);

            var response = Map(payment);
            idempotencyRecord.Status = IdempotencyStatus.Completed;
            idempotencyRecord.PaymentId = payment.Id;
            idempotencyRecord.ResponseStatusCode = StatusCodes.Status201Created;
            idempotencyRecord.ResponseBodyJson = JsonSerializer.Serialize(response, JsonOptions);
            idempotencyRecord.CompletedAt = now;
            await _db.SaveChangesAsync(cancellationToken);

            if (ownsTransaction)
                await transaction.CommitAsync(cancellationToken);
            return response;
        }
        finally
        {
            if (ownsTransaction)
                await transaction.DisposeAsync();
        }
    }

    private static void ValidateTransfer(
        TransferRequestDto request,
        Account source,
        Account destination)
    {
        if (source.Status != AccountStatus.Active || destination.Status != AccountStatus.Active)
            throw new InvalidOperationException("Both accounts must be active.");

        if (!string.Equals(source.Currency, request.Currency, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(destination.Currency, request.Currency, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The transfer currency must match both account currencies.");

        if (source.NormalBalance != destination.NormalBalance)
            throw new InvalidOperationException("Transfers require accounts with the same normal balance type.");
    }

    private static void ApplyBalanceEffect(Account account, LedgerEntryType entryType, decimal amount)
    {
        var increasesBalance = account.NormalBalance == NormalBalance.Debit
            ? entryType == LedgerEntryType.Debit
            : entryType == LedgerEntryType.Credit;

        account.CurrentBalance += increasesBalance ? amount : -amount;
        account.UpdatedAt = DateTime.UtcNow;
    }

    private static string ComputeRequestHash(TransferRequestDto request)
    {
        var canonical = string.Join('|',
            request.SourceAccountId,
            request.DestinationAccountId,
            request.Amount.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture),
            request.Currency.Trim().ToUpperInvariant(),
            request.Description.Trim());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static PaymentResponseDto ReplayOrReject(IdempotencyRecord? record, string requestHash)
    {
        if (record is null)
            throw new ConflictException("The idempotency key is already being processed. Retry shortly.");

        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
            throw new ConflictException("The idempotency key was already used with a different request payload.");

        if (record.Status != IdempotencyStatus.Completed || string.IsNullOrWhiteSpace(record.ResponseBodyJson))
            throw new ConflictException("The idempotency key is already being processed. Retry shortly.");

        var response = JsonSerializer.Deserialize<PaymentResponseDto>(record.ResponseBodyJson, JsonOptions)
            ?? throw new ConflictException("The original idempotent response could not be restored.");
        response.IdempotentReplay = true;
        return response;
    }

    private static bool IsIdempotencyConstraintViolation(DbUpdateException exception)
        => exception.InnerException?.Message.Contains(
            "IX_IdempotencyRecords_UserId_EndpointScope_Key",
            StringComparison.OrdinalIgnoreCase) == true;

    private static string GenerateReference(string prefix)
        => $"{prefix}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..Math.Min(40, prefix.Length + 1 + 14 + 1 + 32)];

    private static PaymentResponseDto Map(Payment payment) => new()
    {
        Id = payment.Id,
        Reference = payment.Reference,
        SourceAccountId = payment.SourceAccountId,
        DestinationAccountId = payment.DestinationAccountId,
        Amount = payment.Amount,
        Currency = payment.Currency,
        Description = payment.LedgerTransaction?.Description ?? string.Empty,
        Status = payment.Status.ToString(),
        LedgerTransactionId = payment.LedgerTransaction?.Id,
        JournalEntryId = payment.LedgerTransaction?.JournalEntry?.Id,
        CreatedAt = payment.CreatedAt,
        PostedAt = payment.PostedAt
    };
}
