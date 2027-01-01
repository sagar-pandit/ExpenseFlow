using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace ExpenseFlow.IntegrationTests;

public class MigrationScriptTests : TestDatabase
{
    public override async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.GetService<IRelationalDatabaseCreator>().CreateAsync();
    }

    [Theory]
    [InlineData(MigrationsSqlGenerationOptions.Script)]
    [InlineData(MigrationsSqlGenerationOptions.Script | MigrationsSqlGenerationOptions.Idempotent)]
    public async Task Script_CreatesUpToDateDatabase(MigrationsSqlGenerationOptions options)
    {
        await using var db = NewContext();
        var script = db.GetService<IMigrator>().GenerateScript(options: options);

        // Like sqlcmd, run each GO batch separately on one connection.
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SET QUOTED_IDENTIFIER OFF"; // sqlcmd's default.
        await command.ExecuteNonQueryAsync();
        foreach (var batch in Regex.Split(script, @"^GO\s*$", RegexOptions.Multiline))
        {
            if (string.IsNullOrWhiteSpace(batch)) continue;
            command.CommandText = batch;
            await command.ExecuteNonQueryAsync();
        }

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var filter = await db.Database
            .SqlQuery<string>($"SELECT filter_definition AS Value FROM sys.indexes WHERE name = 'IX_OutboxMessages_NextAttemptAt'")
            .SingleAsync();
        Assert.Equal("([SentAt] IS NULL AND [FailedAt] IS NULL)", filter);
    }
}
