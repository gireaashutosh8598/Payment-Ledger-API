using AutomatedFinancialLedgerAPI.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutomatedFinancialLedgerAPI.IntegrationTests;

public sealed class SqlServerSchemaTests
{
    [SqlServerFact]
    [Trait("Category", "Integration")]
    public async Task SqlServer_schema_migrations_apply_and_seed_reference_data()
    {
        var connectionString = Environment.GetEnvironmentVariable("SQLSERVER_TEST_CONNECTION");

        var options = new DbContextOptionsBuilder<LedgerDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var db = new LedgerDbContext(options);
        await db.Database.MigrateAsync();

        Assert.True(await db.Database.CanConnectAsync());
        Assert.Equal(2, await db.Roles.CountAsync());
        Assert.Contains(await db.Accounts.ToListAsync(), account => account.Id == 1);
        Assert.Contains(await db.AnomalyRules.ToListAsync(), rule => rule.RuleCode == "LARGE_TRANSFER");
    }
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SQLSERVER_TEST_CONNECTION")))
            Skip = "Set SQLSERVER_TEST_CONNECTION to run SQL Server integration tests.";
    }
}
