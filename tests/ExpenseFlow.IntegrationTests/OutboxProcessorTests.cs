using System.Collections.Concurrent;
using ExpenseFlow.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ExpenseFlow.IntegrationTests;

public class OutboxProcessorTests : TestDatabase
{
    private readonly FakeClock _clock = new();
    private readonly FakeSender _sender = new();

    [Fact]
    public async Task Publish_SendsEachMessageOnce()
    {
        await AddAsync("a", "b");

        await PublishAsync();
        _clock.Now += TimeSpan.FromDays(1);
        await PublishAsync();

        Assert.Equal(["a", "b"], _sender.Sent);
    }

    [Fact]
    public async Task Publish_FromSeveralInstancesAtOnce_SendsEachMessageOnce()
    {
        var payloads = Enumerable.Range(0, 20).Select(i => $"m{i:00}").ToArray();
        await AddAsync(payloads);
        _sender.Delay = TimeSpan.FromMilliseconds(20);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PublishAsync()));

        Assert.Equal(payloads, _sender.Sent.Order());
    }

    [Fact]
    public async Task Publish_WhenOldestMessageFails_StillSendsTheRest()
    {
        await AddAsync("bad", "good");
        _sender.Failing = "bad";

        await PublishAsync();

        Assert.Equal(["good"], _sender.Sent);
    }

    [Fact]
    public async Task Publish_RetriesFailedMessageAfterDelay()
    {
        await AddAsync("a");
        _sender.Failing = "a";
        await PublishAsync();
        _sender.Failing = null;

        await PublishAsync();
        Assert.Empty(_sender.Sent);

        _clock.Now += TimeSpan.FromMinutes(1);
        await PublishAsync();
        Assert.Equal(["a"], _sender.Sent);
    }

    [Fact]
    public async Task Publish_SetsRefusedMessageAsideAfterMaxAttempts()
    {
        await AddAsync("bad");
        _sender.Failing = "bad";
        _sender.Error = new MessageRejectedException("Too large.", new Exception());

        for (var i = 0; i < OutboxProcessor.MaxAttempts + 3; i++)
        {
            await PublishAsync();
            _clock.Now += TimeSpan.FromHours(1);
        }

        Assert.Equal(OutboxProcessor.MaxAttempts, _sender.Calls);
        await using var db = NewContext();
        var message = await db.OutboxMessages.SingleAsync();
        Assert.NotNull(message.FailedAt);
        Assert.Null(message.SentAt);
    }

    [Fact]
    public async Task Publish_AfterLongOutage_StillSendsMessage()
    {
        await AddAsync("a");
        _sender.Failing = "a";
        for (var i = 0; i < OutboxProcessor.MaxAttempts * 3; i++)
        {
            await PublishAsync();
            _clock.Now += TimeSpan.FromHours(1);
        }

        _sender.Failing = null;
        await PublishAsync();

        Assert.Equal(["a"], _sender.Sent);
    }

    [Fact]
    public async Task DeleteOldSent_KeepsRecentUnsentAndFailedMessages()
    {
        var old = _clock.Now - OutboxProcessor.SentRetention - TimeSpan.FromDays(1);
        await using (var db = NewContext())
        {
            db.OutboxMessages.AddRange(
                new OutboxMessage { Id = Guid.NewGuid(), Payload = "old-sent", CreatedAt = old, SentAt = old },
                new OutboxMessage { Id = Guid.NewGuid(), Payload = "recent-sent", CreatedAt = old, SentAt = _clock.Now },
                new OutboxMessage { Id = Guid.NewGuid(), Payload = "unsent", CreatedAt = old },
                new OutboxMessage { Id = Guid.NewGuid(), Payload = "failed", CreatedAt = old, FailedAt = old });
            await db.SaveChangesAsync();
        }

        await using (var db = NewContext())
            await Processor(db).DeleteOldSentAsync(default);

        await using var check = NewContext();
        var left = await check.OutboxMessages.Select(m => m.Payload).ToListAsync();
        Assert.Equal(["failed", "recent-sent", "unsent"], left.Order());
    }

    private OutboxProcessor Processor(ExpenseDbContext db) =>
        new(db, _sender, _clock, NullLogger<OutboxProcessor>.Instance);

    private async Task PublishAsync()
    {
        await using var db = NewContext();
        await Processor(db).PublishAsync(default);
    }

    private async Task AddAsync(params string[] payloads)
    {
        await using var db = NewContext();
        db.OutboxMessages.AddRange(payloads.Select((payload, i) => new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Payload = payload,
            CreatedAt = _clock.Now.AddMinutes(i - 60),
            NextAttemptAt = _clock.Now.AddMinutes(i - 60)
        }));
        await db.SaveChangesAsync();
    }

    private class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private class FakeSender : IMessageSender
    {
        private int _calls;

        public ConcurrentQueue<string> Sent { get; } = new();
        public int Calls => _calls;
        public string? Failing { get; set; }
        public Exception Error { get; set; } = new InvalidOperationException("Queue unreachable.");
        public TimeSpan Delay { get; set; }

        public async Task SendAsync(string payload, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            await Task.Delay(Delay, ct);
            if (payload == Failing)
                throw Error;
            Sent.Enqueue(payload);
        }
    }
}
