using AutomatedFinancialLedgerAPI.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AutomatedFinancialLedgerAPI.Data;

/// <summary>
/// EF Core model for the normalized payment ledger schema.
/// Financial writes are performed by application services inside explicit
/// SQL Server transactions; this context defines the relational invariants.
/// </summary>
public sealed class LedgerDbContext : DbContext
{
    public LedgerDbContext(DbContextOptions<LedgerDbContext> options) : base(options)
    {
    }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<AccountMember> AccountMembers => Set<AccountMember>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<LedgerTransaction> LedgerTransactions => Set<LedgerTransaction>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<ReconciliationRun> ReconciliationRuns => Set<ReconciliationRun>();
    public DbSet<ReconciliationResult> ReconciliationResults => Set<ReconciliationResult>();
    public DbSet<AnomalyRule> AnomalyRules => Set<AnomalyRule>();
    public DbSet<AnomalyFlag> AnomalyFlags => Set<AnomalyFlag>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureIdentity(modelBuilder);
        ConfigureAccounts(modelBuilder);
        ConfigurePayments(modelBuilder);
        ConfigureLedger(modelBuilder);
        ConfigureOperations(modelBuilder);
        ConfigureAudit(modelBuilder);
        SeedReferenceData(modelBuilder);
    }

    private static void ConfigureIdentity(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Id).HasMaxLength(32);
            entity.Property(user => user.FullName).HasMaxLength(100).IsRequired();
            entity.Property(user => user.Email).HasMaxLength(200).IsRequired();
            entity.Property(user => user.NormalizedEmail).HasMaxLength(200).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
            entity.HasIndex(user => user.NormalizedEmail).IsUnique();
            entity.Property(user => user.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(user => user.UpdatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(role => role.Id);
            entity.Property(role => role.Name).HasMaxLength(50).IsRequired();
            entity.HasIndex(role => role.Name).IsUnique();
        });

        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.ToTable("UserRoles");
            entity.HasKey(userRole => new { userRole.UserId, userRole.RoleId });
            entity.HasOne(userRole => userRole.User)
                .WithMany(user => user.UserRoles)
                .HasForeignKey(userRole => userRole.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(userRole => userRole.Role)
                .WithMany(role => role.UserRoles)
                .HasForeignKey(userRole => userRole.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureAccounts(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("Accounts", table =>
            {
                table.HasCheckConstraint("CK_Accounts_AccountNumberNotBlank", "LEN(LTRIM(RTRIM([AccountNumber]))) > 0");
                table.HasCheckConstraint("CK_Accounts_CurrencyLength", "LEN([Currency]) = 3");
            });
            entity.HasKey(account => account.Id);
            entity.Property(account => account.AccountNumber).HasMaxLength(30).IsRequired();
            entity.Property(account => account.Name).HasMaxLength(200).IsRequired();
            entity.Property(account => account.Description).HasMaxLength(1000);
            entity.Property(account => account.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
            entity.Property(account => account.OpeningBalance).HasPrecision(19, 4);
            entity.Property(account => account.CurrentBalance).HasPrecision(19, 4);
            entity.Property(account => account.CreatedByUserId).HasMaxLength(32).IsRequired();
            entity.Property(account => account.RowVersion).IsRowVersion().IsConcurrencyToken();
            entity.HasIndex(account => account.AccountNumber).IsUnique();
            entity.HasIndex(account => new { account.Status, account.Currency });
        });

        modelBuilder.Entity<AccountMember>(entity =>
        {
            entity.ToTable("AccountMembers");
            entity.HasKey(member => new { member.AccountId, member.UserId });
            entity.Property(member => member.UserId).HasMaxLength(32).IsRequired();
            entity.HasOne(member => member.Account)
                .WithMany(account => account.Members)
                .HasForeignKey(member => member.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(member => member.User)
                .WithMany(user => user.AccountMemberships)
                .HasForeignKey(member => member.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigurePayments(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments", table =>
            {
                table.HasCheckConstraint("CK_Payments_PositiveAmount", "[Amount] > 0");
                table.HasCheckConstraint("CK_Payments_DifferentAccounts", "[SourceAccountId] <> [DestinationAccountId]");
                table.HasCheckConstraint("CK_Payments_CurrencyLength", "LEN([Currency]) = 3");
            });
            entity.HasKey(payment => payment.Id);
            entity.Property(payment => payment.Reference).HasMaxLength(64).IsRequired();
            entity.Property(payment => payment.Amount).HasPrecision(19, 4);
            entity.Property(payment => payment.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
            entity.Property(payment => payment.RequestedByUserId).HasMaxLength(32).IsRequired();
            entity.Property(payment => payment.FailureCode).HasMaxLength(100);
            entity.Property(payment => payment.FailureReason).HasMaxLength(1000);
            entity.HasIndex(payment => payment.Reference).IsUnique();
            entity.HasIndex(payment => new { payment.RequestedByUserId, payment.CreatedAt });
            entity.HasOne(payment => payment.SourceAccount)
                .WithMany()
                .HasForeignKey(payment => payment.SourceAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(payment => payment.DestinationAccount)
                .WithMany()
                .HasForeignKey(payment => payment.DestinationAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(payment => payment.RequestedByUser)
                .WithMany()
                .HasForeignKey(payment => payment.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<IdempotencyRecord>(entity =>
        {
            entity.ToTable("IdempotencyRecords");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.UserId).HasMaxLength(32).IsRequired();
            entity.Property(record => record.EndpointScope).HasMaxLength(100).IsRequired();
            entity.Property(record => record.Key).HasMaxLength(200).IsRequired();
            entity.Property(record => record.RequestHash).HasMaxLength(128).IsRequired();
            entity.Property(record => record.ResponseBodyJson).HasColumnType("nvarchar(max)");
            entity.Property(record => record.RowVersion).IsRowVersion().IsConcurrencyToken();
            entity.HasIndex(record => new { record.UserId, record.EndpointScope, record.Key }).IsUnique();
            entity.HasIndex(record => record.ExpiresAt);
            entity.HasOne(record => record.User)
                .WithMany()
                .HasForeignKey(record => record.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(record => record.Payment)
                .WithMany()
                .HasForeignKey(record => record.PaymentId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureLedger(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LedgerTransaction>(entity =>
        {
            entity.ToTable("LedgerTransactions");
            entity.HasKey(transaction => transaction.Id);
            entity.Property(transaction => transaction.Reference).HasMaxLength(64).IsRequired();
            entity.Property(transaction => transaction.Description).HasMaxLength(500).IsRequired();
            entity.Property(transaction => transaction.CreatedByUserId).HasMaxLength(32).IsRequired();
            entity.HasIndex(transaction => transaction.Reference).IsUnique();
            entity.HasIndex(transaction => new { transaction.Status, transaction.TransactionDate });
            entity.HasIndex(transaction => transaction.PaymentId).IsUnique().HasFilter("[PaymentId] IS NOT NULL");
            entity.HasOne(transaction => transaction.ReversalOfTransaction)
                .WithMany()
                .HasForeignKey(transaction => transaction.ReversalOfTransactionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<JournalEntry>(entity =>
        {
            entity.ToTable("JournalEntries", table =>
                table.HasCheckConstraint("CK_JournalEntries_NonNegativeTotals", "[TotalDebits] >= 0 AND [TotalCredits] >= 0"));
            entity.HasKey(journal => journal.Id);
            entity.Property(journal => journal.JournalNumber).HasMaxLength(64).IsRequired();
            entity.Property(journal => journal.TotalDebits).HasPrecision(19, 4);
            entity.Property(journal => journal.TotalCredits).HasPrecision(19, 4);
            entity.Property(journal => journal.RowVersion).IsRowVersion().IsConcurrencyToken();
            entity.HasIndex(journal => journal.JournalNumber).IsUnique();
            entity.HasIndex(journal => new { journal.Status, journal.PostedAt });
            entity.HasOne(journal => journal.LedgerTransaction)
                .WithOne(transaction => transaction.JournalEntry)
                .HasForeignKey<JournalEntry>(journal => journal.LedgerTransactionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LedgerEntry>(entity =>
        {
            entity.ToTable("LedgerEntries", table =>
            {
                table.HasCheckConstraint("CK_LedgerEntries_PositiveAmount", "[Amount] > 0");
                table.HasCheckConstraint("CK_LedgerEntries_PositiveLineNumber", "[LineNumber] > 0");
                table.HasCheckConstraint("CK_LedgerEntries_CurrencyLength", "LEN([Currency]) = 3");
            });
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Amount).HasPrecision(19, 4);
            entity.Property(entry => entry.Currency).HasMaxLength(3).IsFixedLength().IsRequired();
            entity.HasIndex(entry => new { entry.AccountId, entry.CreatedAt });
            entity.HasIndex(entry => new { entry.JournalEntryId, entry.LineNumber }).IsUnique();
            entity.HasOne(entry => entry.JournalEntry)
                .WithMany(journal => journal.Entries)
                .HasForeignKey(entry => entry.JournalEntryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(entry => entry.Account)
                .WithMany(account => account.LedgerEntries)
                .HasForeignKey(entry => entry.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureOperations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ReconciliationRun>(entity =>
        {
            entity.ToTable("ReconciliationRuns");
            entity.HasKey(run => run.Id);
            entity.Property(run => run.RequestedByUserId).HasMaxLength(32).IsRequired();
            entity.Property(run => run.Status).HasMaxLength(30).IsRequired();
            entity.Property(run => run.FailureReason).HasMaxLength(1000);
            entity.HasIndex(run => run.StartedAt);
            entity.HasOne(run => run.RequestedByUser)
                .WithMany()
                .HasForeignKey(run => run.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReconciliationResult>(entity =>
        {
            entity.ToTable("ReconciliationResults");
            entity.HasKey(result => result.Id);
            entity.Property(result => result.CalculatedBalance).HasPrecision(19, 4);
            entity.Property(result => result.StoredBalance).HasPrecision(19, 4);
            entity.Property(result => result.Difference).HasPrecision(19, 4);
            entity.HasIndex(result => new { result.ReconciliationRunId, result.AccountId }).IsUnique();
            entity.HasOne(result => result.ReconciliationRun)
                .WithMany(run => run.Results)
                .HasForeignKey(result => result.ReconciliationRunId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(result => result.Account)
                .WithMany()
                .HasForeignKey(result => result.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AnomalyRule>(entity =>
        {
            entity.ToTable("AnomalyRules");
            entity.HasKey(rule => rule.Id);
            entity.Property(rule => rule.RuleCode).HasMaxLength(80).IsRequired();
            entity.Property(rule => rule.Description).HasMaxLength(500).IsRequired();
            entity.Property(rule => rule.AmountThreshold).HasPrecision(19, 4);
            entity.HasIndex(rule => rule.RuleCode).IsUnique();
        });

        modelBuilder.Entity<AnomalyFlag>(entity =>
        {
            entity.ToTable("AnomalyFlags");
            entity.HasKey(flag => flag.Id);
            entity.Property(flag => flag.RuleCode).HasMaxLength(80).IsRequired();
            entity.Property(flag => flag.Reason).HasMaxLength(1000).IsRequired();
            entity.HasIndex(flag => new { flag.DetectedAt, flag.Severity });
            entity.HasOne(flag => flag.Payment)
                .WithMany()
                .HasForeignKey(flag => flag.PaymentId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(flag => flag.LedgerTransaction)
                .WithMany()
                .HasForeignKey(flag => flag.LedgerTransactionId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(flag => flag.ResolvedByUser)
                .WithMany()
                .HasForeignKey(flag => flag.ResolvedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureAudit(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(log => log.Id);
            entity.Property(log => log.ActorId).HasMaxLength(32).IsRequired();
            entity.Property(log => log.Action).HasMaxLength(50).IsRequired();
            entity.Property(log => log.EntityType).HasMaxLength(80).IsRequired();
            entity.Property(log => log.CorrelationId).HasMaxLength(64);
            entity.Property(log => log.OldValues).HasColumnType("nvarchar(max)");
            entity.Property(log => log.NewValues).HasColumnType("nvarchar(max)");
            entity.Property(log => log.IpAddress).HasMaxLength(50);
            entity.Property(log => log.UserAgent).HasMaxLength(500);
            entity.HasIndex(log => log.CreatedAt);
            entity.HasIndex(log => new { log.EntityType, log.EntityId });
        });
    }

    private static void SeedReferenceData(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>().HasData(
            new Role { Id = 1, Name = "Admin" },
            new Role { Id = 2, Name = "User" });

        modelBuilder.Entity<AnomalyRule>().HasData(
            new AnomalyRule
            {
                Id = 1,
                RuleCode = "LARGE_TRANSFER",
                Description = "Transfer amount exceeds the configured threshold.",
                AmountThreshold = 10000m,
                IsEnabled = true,
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new AnomalyRule
            {
                Id = 2,
                RuleCode = "RAPID_REPEATED_ATTEMPTS",
                Description = "Multiple payment attempts occurred within the configured window.",
                WindowMinutes = 10,
                MaxAttempts = 3,
                IsEnabled = true,
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            });

        modelBuilder.Entity<Account>().HasData(new Account
        {
            Id = 1,
            AccountNumber = "9999",
            Name = "Opening Balance Equity",
            Description = "System balancing account for opening balances.",
            Type = Domain.Enums.AccountType.Equity,
            Category = Domain.Enums.AccountCategory.OwnersEquity,
            NormalBalance = Domain.Enums.NormalBalance.Credit,
            Currency = "USD",
            Status = Domain.Enums.AccountStatus.Active,
            OpeningBalance = 0,
            CurrentBalance = 0,
            CreatedByUserId = "SYSTEM",
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
    }
}
