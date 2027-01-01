using System.Text.Json;
using ExpenseFlow.Application.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ExpenseFlow.Infrastructure;

/// <summary>Creates one notification per decision, however often and concurrently its message is delivered.</summary>
public class DecisionNotifier(ExpenseDbContext db, TimeProvider time, ILogger<DecisionNotifier> logger)
{
    private const int PrimaryKeyViolation = 2627;

    // Without these, a payload with no MessageId would be read as Guid.Empty and later ones dropped as duplicates.
    private static readonly JsonSerializerOptions Strict = new()
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    /// <exception cref="JsonException">The payload is not a complete <see cref="ClaimDecided"/>.</exception>
    public async Task HandleAsync(string payload, CancellationToken ct)
    {
        var decision = JsonSerializer.Deserialize<ClaimDecided>(payload, Strict)
            ?? throw new JsonException("The payload is null.");

        // Only keeps ordinary duplicates from filling the log with errors. The primary key is what guarantees it.
        if (await db.Notifications.AnyAsync(n => n.MessageId == decision.MessageId, ct))
        {
            LogDuplicate(decision.MessageId);
            return;
        }

        db.Notifications.Add(new Notification
        {
            MessageId = decision.MessageId,
            ClaimId = decision.ClaimId,
            EmployeeId = decision.EmployeeId,
            Text = $"Your expense claim was {decision.Status.ToLowerInvariant()}.",
            CreatedAt = time.GetUtcNow()
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: PrimaryKeyViolation })
        {
            // Another delivery of the same message was being handled at the same time.
            LogDuplicate(decision.MessageId);
            return;
        }

        logger.LogInformation("Created notification for decision message {MessageId}", decision.MessageId);
    }

    private void LogDuplicate(Guid messageId) =>
        logger.LogInformation("Ignored duplicate decision message {MessageId}", messageId);
}
