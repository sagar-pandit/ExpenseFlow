using System.Text.Json;
using ExpenseFlow.Application.Claims;

namespace ExpenseFlow.Infrastructure;

public class OutboxMessage
{
    public Guid Id { get; set; }
    public string Payload { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public int Attempts { get; set; }

    /// <summary>How many of the attempts failed because the queue refused this message.</summary>
    public int Refusals { get; set; }

    public DateTimeOffset NextAttemptAt { get; set; }

    /// <summary>Set when the queue has refused the message too often. The message is kept but no longer retried.</summary>
    public DateTimeOffset? FailedAt { get; set; }
}

public class EfOutbox(ExpenseDbContext db) : IOutbox
{
    public void Add(ClaimDecided message) =>
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = message.MessageId,
            Payload = JsonSerializer.Serialize(message),
            CreatedAt = message.DecidedAt,
            NextAttemptAt = message.DecidedAt
        });
}