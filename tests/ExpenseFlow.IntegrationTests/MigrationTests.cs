using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ExpenseFlow.IntegrationTests;

public class MigrationTests : TestDatabase
{
    public override async Task InitializeAsync()
    {
        await using var db = NewContext();
        await db.GetService<IMigrator>().MigrateAsync("AddOutbox");
    }

    [Fact]
    public async Task ExistingClaims_GetDecisionTimeAndPlausibleSubmissionDate()
    {
        var decided = Guid.NewGuid();
        var submitted = Guid.NewGuid();
        var decidedAt = new DateTimeOffset(2026, 12, 30, 18, 0, 0, TimeSpan.Zero);
        var submittedAt = new DateTimeOffset(2026, 12, 30, 17, 0, 0, TimeSpan.Zero);
        var payload = $$"""{"ClaimId":"{{decided}}"}""";
        await using var db = NewContext();
        await db.Database.ExecuteSqlAsync($"""
            INSERT Claims (Id, EmployeeId, Amount, Status, SubmittedAt, DecidedBy) VALUES
                ({decided}, 'emp-1', 10, 'Approved', '0001-01-01T00:00:00+00:00', 'mgr-1'),
                ({submitted}, 'emp-1', 10, 'Submitted', {submittedAt}, NULL);
            INSERT OutboxMessages (Id, Payload, CreatedAt) VALUES ({Guid.NewGuid()}, {payload}, {decidedAt});
            """);

        await db.Database.MigrateAsync();

        var first = await db.Claims.SingleAsync(c => c.Id == decided);
        var second = await db.Claims.SingleAsync(c => c.Id == submitted);
        Assert.Equal(decidedAt, first.DecidedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.Zero), first.SubmittedAt);
        Assert.Null(second.DecidedAt);
        Assert.Equal(submittedAt, second.SubmittedAt);
    }
}
