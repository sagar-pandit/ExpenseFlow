using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ExpenseFlow.Infrastructure;

/// <summary>
/// Sends outbox messages at least once. A message can still be sent twice if the process stops between
/// sending it and recording that, so consumers must ignore a MessageId they have already handled.
/// </summary>
public class OutboxProcessor(
    ExpenseDbContext db, IMessageSender sender, TimeProvider time, ILogger<OutboxProcessor> logger)
{
    /// <summary>
    /// How often a message is tried before it is set aside, if the queue refuses it. Other failures, such as an
    /// unreachable queue, are not the message's fault and are retried until they succeed.
    /// </summary>
    public const int MaxAttempts = 10;

    public static readonly TimeSpan SentRetention = TimeSpan.FromDays(30);

    private const int BatchSize = 20;

    // Must stay shorter than the shortest RetryDelay, so a message isn't claimed again while it is being sent.
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

    public async Task PublishAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var due = await db.OutboxMessages
            .Where(m => m.SentAt == null && m.FailedAt == null && m.NextAttemptAt <= now)
            .OrderBy(m => m.CreatedAt)
            .Take(BatchSize)
            .Select(m => new { m.Id, m.Payload, m.Attempts })
            .ToListAsync(ct);

        foreach (var message in due)
        {
            var attempt = message.Attempts + 1;
            if (!await TryClaimAsync(message.Id, attempt, ct))
                continue; // Another instance has it.

            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(SendTimeout);
                await sender.SendAsync(message.Payload, timeout.Token);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                await RecordFailureAsync(message.Id, attempt, ex, ct);
                continue;
            }

            // Not cancellable: the message is out, so stopping here would send it again.
            var sentAt = time.GetUtcNow();
            await db.OutboxMessages
                .Where(m => m.Id == message.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.SentAt, sentAt), CancellationToken.None);
            logger.LogInformation("Sent outbox message {MessageId}", message.Id);
        }
    }

    public Task<int> DeleteOldSentAsync(CancellationToken ct)
    {
        var cutoff = time.GetUtcNow() - SentRetention;
        return db.OutboxMessages.Where(m => m.SentAt < cutoff).ExecuteDeleteAsync(ct);
    }

    // The Attempts check lets only one instance win. Moving NextAttemptAt forward both hides the message
    // while it is being sent and schedules the retry if sending fails or the process stops.
    private async Task<bool> TryClaimAsync(Guid id, int attempt, CancellationToken ct)
    {
        var nextAttemptAt = time.GetUtcNow() + RetryDelay(attempt);
        var claimed = await db.OutboxMessages
            .Where(m => m.Id == id && m.Attempts == attempt - 1 && m.SentAt == null && m.FailedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.Attempts, attempt)
                .SetProperty(m => m.NextAttemptAt, nextAttemptAt), ct);
        return claimed == 1;
    }

    private async Task RecordFailureAsync(Guid id, int attempt, Exception ex, CancellationToken ct)
    {
        if (attempt < MaxAttempts || ex is not MessageRejectedException)
        {
            // A long outage is logged as an error so that it gets noticed.
            var level = attempt < MaxAttempts ? LogLevel.Warning : LogLevel.Error;
            logger.Log(level, ex, "Attempt {Attempt} to send outbox message {MessageId} failed. Will retry.", attempt, id);
            return;
        }

        var failedAt = time.GetUtcNow();
        await db.OutboxMessages
            .Where(m => m.Id == id && m.Attempts == attempt)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.FailedAt, failedAt), ct);
        logger.LogError(ex, "Gave up on outbox message {MessageId} after {Attempt} attempts.", id, attempt);
    }

    // 1, 2, 4, 8, 16, 32, then every 60 minutes: about four hours before a refused message is set aside.
    private static TimeSpan RetryDelay(int attempt) =>
        TimeSpan.FromMinutes(Math.Min(Math.Pow(2, attempt - 1), 60));
}
