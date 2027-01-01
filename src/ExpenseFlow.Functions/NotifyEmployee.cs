using ExpenseFlow.Infrastructure;
using Microsoft.Azure.Functions.Worker;

namespace ExpenseFlow.Functions;

public class NotifyEmployee(DecisionNotifier notifier)
{
    // If this throws, the message is retried as set in host.json and then moved to claim-decisions-poison.
    [Function(nameof(NotifyEmployee))]
    public Task RunAsync([QueueTrigger("claim-decisions")] string payload, CancellationToken ct) =>
        notifier.HandleAsync(payload, ct);
}
