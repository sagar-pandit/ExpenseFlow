using System.Text.Json;
using ExpenseFlow.Application.Claims;
using ExpenseFlow.Domain;
using ExpenseFlow.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ExpenseFlow.IntegrationTests;

public class DecisionNotifierTests : TestDatabase
{
    [Fact]
    public async Task Handle_NotifiesEmployeeOfDecisionFromOutbox()
    {
        var payload = await DecideClaimAsync();

        await HandleAsync(payload);

        await using var db = NewContext();
        var claim = await db.Claims.SingleAsync();
        var notification = await db.Notifications.SingleAsync();
        Assert.Equal((await db.OutboxMessages.SingleAsync()).Id, notification.MessageId);
        Assert.Equal(claim.Id, notification.ClaimId);
        Assert.Equal("emp-1", notification.EmployeeId);
        Assert.Equal("Your expense claim was approved.", notification.Text);
    }

    [Fact]
    public async Task Handle_DuplicateMessage_IsProcessedOnlyOnce()
    {
        var payload = await DecideClaimAsync();

        await HandleAsync(payload);
        await HandleAsync(payload);

        await using var db = NewContext();
        Assert.Equal(1, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task Handle_SimultaneousDuplicates_AreProcessedOnlyOnce()
    {
        var payload = await DecideClaimAsync();

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => HandleAsync(payload)));

        await using var db = NewContext();
        Assert.Equal(1, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task Handle_DifferentMessages_AreAllProcessed()
    {
        await HandleAsync(await DecideClaimAsync());
        await HandleAsync(await DecideClaimAsync());

        await using var db = NewContext();
        Assert.Equal(2, await db.Notifications.CountAsync());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"ClaimId":"7f0c1f0e-6a0b-4b53-9d55-0d3c5a0f5a11","EmployeeId":"emp-1","Status":"Approved","DecidedBy":"mgr-1","DecidedAt":"2027-01-01T12:00:00+00:00"}""")]
    public async Task Handle_IncompletePayload_ThrowsSoItIsNotLost(string payload)
    {
        await Assert.ThrowsAsync<JsonException>(() => HandleAsync(payload));

        await using var db = NewContext();
        Assert.Empty(await db.Notifications.ToListAsync());
    }

    private async Task HandleAsync(string payload)
    {
        await using var db = NewContext();
        await new DecisionNotifier(db, TimeProvider.System, NullLogger<DecisionNotifier>.Instance)
            .HandleAsync(payload, default);
    }

    /// <summary>Approves a new claim through the service and returns the message it put in the outbox.</summary>
    private async Task<string> DecideClaimAsync()
    {
        await using var db = NewContext();
        var claim = new ExpenseClaim("emp-1", 10m);
        db.Claims.Add(claim);
        await db.SaveChangesAsync();
        await new ClaimService(new ClaimRepository(db), new EfOutbox(db)).ApproveAsync(claim.Id, "mgr-1", default);
        return db.OutboxMessages.Local.Single().Payload;
    }
}
