using Azure.Storage.Queues;

namespace ExpenseFlow.Infrastructure;

public interface IMessageSender
{
    Task SendAsync(string payload, CancellationToken ct);
}

public class StorageQueueSender(QueueClient queue) : IMessageSender
{
    public async Task SendAsync(string payload, CancellationToken ct)
    {
        await queue.CreateIfNotExistsAsync(cancellationToken: ct);
        await queue.SendMessageAsync(payload, ct);
    }
}