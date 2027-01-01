using System.Text.Json;
using System.Text.RegularExpressions;
using ExpenseFlow.Application.Claims;
using ExpenseFlow.Domain;
using ExpenseFlow.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ExpenseFlow.IntegrationTests;

/// <summary>Runs the SQL from the README as written, with sqlcmd's default of QUOTED_IDENTIFIER OFF.</summary>
public class ReadmeSqlTests : TestDatabase
{
    [Fact]
    public async Task ResendRefusedMessages_MakesThemDueAgain()
    {
        var id = Guid.NewGuid();
        await using var db = NewContext();
        await db.Database.ExecuteSqlAsync($"""
            INSERT OutboxMessages (Id, Payload, CreatedAt, Attempts, Refusals, NextAttemptAt, FailedAt)
            VALUES ({id}, '', SYSDATETIMEOFFSET(), 12, 10, '2099-01-01', SYSDATETIMEOFFSET());
            """);

        await RunReadmeSqlAsync("UPDATE OutboxMessages SET FailedAt = NULL");

        var message = await db.OutboxMessages.SingleAsync();
        Assert.Null(message.FailedAt);
        Assert.Equal(0, message.Attempts);
        Assert.Equal(0, message.Refusals);
        Assert.True(message.NextAttemptAt < new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task ConvertUserIds_UpdatesClaimsNotificationsAndUnsentMessages()
    {
        var sentId = await AddDecidedClaimAsync(sent: true);
        var unsentId = await AddDecidedClaimAsync(sent: false);

        await RunReadmeSqlAsync("CREATE TABLE #UserIds");

        await using var db = NewContext();
        Assert.All(await db.Claims.ToListAsync(), claim =>
        {
            Assert.Equal("<sub of alice>", claim.EmployeeId);
            Assert.Equal("<sub of mona>", claim.DecidedBy);
        });

        Assert.Equal("<sub of alice>", (await db.Notifications.SingleAsync()).EmployeeId);

        var unsent = await MessageAsync(db, unsentId);
        Assert.Equal("<sub of alice>", unsent.EmployeeId);
        Assert.Equal("<sub of mona>", unsent.DecidedBy);
        Assert.Equal(unsentId, unsent.MessageId);
        Assert.Equal("Approved", unsent.Status);

        Assert.Equal("alice", (await MessageAsync(db, sentId)).EmployeeId); // A record of what was sent.
    }

    private async Task<Guid> AddDecidedClaimAsync(bool sent)
    {
        await using var db = NewContext();
        var claim = new ExpenseClaim("alice", 10m);
        claim.Approve("mona");
        db.Claims.Add(claim);

        var messageId = Guid.NewGuid();
        new EfOutbox(db).Add(new ClaimDecided(
            messageId, claim.Id, claim.EmployeeId, claim.Status.ToString(), claim.DecidedBy!, claim.DecidedAt!.Value));
        if (sent)
        {
            db.OutboxMessages.Local.Single().SentAt = DateTimeOffset.UtcNow;
            db.Notifications.Add(new Notification { MessageId = messageId, ClaimId = claim.Id, EmployeeId = claim.EmployeeId });
        }
        await db.SaveChangesAsync();
        return messageId;
    }

    private static async Task<ClaimDecided> MessageAsync(ExpenseDbContext db, Guid id) =>
        JsonSerializer.Deserialize<ClaimDecided>((await db.OutboxMessages.SingleAsync(m => m.Id == id)).Payload)!;

    private async Task RunReadmeSqlAsync(string contained)
    {
        var readme = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "README.md"));
        var sql = Regex.Matches(readme, "```sql(.*?)```", RegexOptions.Singleline)
            .Select(m => m.Groups[1].Value)
            .Single(s => s.Contains(contained));

        await using var db = NewContext();
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SET QUOTED_IDENTIFIER OFF";
        await command.ExecuteNonQueryAsync();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
