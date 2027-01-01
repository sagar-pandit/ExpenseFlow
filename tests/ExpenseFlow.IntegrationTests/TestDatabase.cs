using ExpenseFlow.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

// Creating several databases at once can stall LocalDB long enough for connections to time out.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ExpenseFlow.IntegrationTests;

/// <summary>A new, migrated SQL Server database for each test, dropped afterwards.</summary>
public abstract class TestDatabase : IAsyncLifetime
{
    private static readonly string Server =
        Environment.GetEnvironmentVariable("EXPENSEFLOW_TEST_SQL")
        ?? @"Server=(localdb)\ExpenseFlow;Integrated Security=true;TrustServerCertificate=true";

    protected string ConnectionString { get; } = new SqlConnectionStringBuilder(Server)
    {
        InitialCatalog = $"ExpenseFlowTests_{Guid.NewGuid():N}"
    }.ConnectionString;

    protected ExpenseDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ExpenseDbContext>().UseSqlServer(ConnectionString).Options);

    public virtual async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }

    public virtual async Task DisposeAsync()
    {
        await using var db = NewContext();
        await db.Database.EnsureDeletedAsync();
    }
}
