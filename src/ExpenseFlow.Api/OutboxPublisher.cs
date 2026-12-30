using ExpenseFlow.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ExpenseFlow.Api;

public class OutboxPublisher(IServiceScopeFactory scopes, ILogger<OutboxPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await PublishAsync(ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Could not publish outbox messages. Will retry.");
            }
        }
    }

    private async Task PublishAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ExpenseDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<IMessageSender>();

        var messages = await db.OutboxMessages
            .Where(m => m.SentAt == null)
            .OrderBy(m => m.CreatedAt)
            .Take(20)
            .ToListAsync(ct);

        foreach (var message in messages)
        {
            await sender.SendAsync(message.Payload, ct);
            message.SentAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Sent outbox message {MessageId}", message.Id);
        }
    }
}