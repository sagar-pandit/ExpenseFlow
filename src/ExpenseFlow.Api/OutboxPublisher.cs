using ExpenseFlow.Infrastructure;

namespace ExpenseFlow.Api;

public class OutboxPublisher(IServiceScopeFactory scopes, ILogger<OutboxPublisher> logger) : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var nextCleanup = DateTimeOffset.UtcNow;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<OutboxProcessor>();
                await processor.PublishAsync(ct);

                if (DateTimeOffset.UtcNow >= nextCleanup)
                {
                    await processor.DeleteOldSentAsync(ct);
                    nextCleanup = DateTimeOffset.UtcNow + CleanupInterval;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Could not process the outbox. Will retry.");
            }
        }
    }
}
