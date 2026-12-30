using System.Text.Json;
using ExpenseFlow.Application.Claims;

namespace ExpenseFlow.Infrastructure;

public class OutboxMessage
{
    public Guid Id { get; set; }
    public string Payload { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}

public class EfOutbox(ExpenseDbContext db) : IOutbox
{
    public void Add(ClaimDecided message) =>
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = message.MessageId,
            Payload = JsonSerializer.Serialize(message),
            CreatedAt = message.DecidedAt
        });
}