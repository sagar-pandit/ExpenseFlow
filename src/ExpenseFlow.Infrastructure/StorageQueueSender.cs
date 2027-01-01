using Azure;
using Azure.Storage.Queues;

namespace ExpenseFlow.Infrastructure;

/// <summary>The queue refused this particular message, so sending it again is unlikely to help.</summary>
public class MessageRejectedException(string message, Exception inner) : Exception(message, inner);

public interface IMessageSender
{
    /// <exception cref="MessageRejectedException">The message itself was refused, for example as too large.</exception>
    Task SendAsync(string payload, CancellationToken ct);
}

public class StorageQueueSender(QueueClient queue) : IMessageSender
{
    // Azure deletes messages after seven days by default, which would lose decisions if the consumer is down for longer.
    private static readonly TimeSpan NeverExpires = TimeSpan.FromSeconds(-1);

    public async Task SendAsync(string payload, CancellationToken ct)
    {
        await queue.CreateIfNotExistsAsync(cancellationToken: ct);
        try
        {
            await queue.SendMessageAsync(payload, timeToLive: NeverExpires, cancellationToken: ct);
        }
        catch (RequestFailedException ex) when (ex.Status is 400 or 413)
        {
            throw new MessageRejectedException($"The queue refused the message: {ex.ErrorCode}.", ex);
        }
    }
}