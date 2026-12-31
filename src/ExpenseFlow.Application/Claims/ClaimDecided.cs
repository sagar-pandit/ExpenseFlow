namespace ExpenseFlow.Application.Claims;

/// <summary>
/// Can be delivered more than once. Consumers must ignore a <paramref name="MessageId"/> they have already handled.
/// </summary>
public record ClaimDecided(
    Guid MessageId, Guid ClaimId, string EmployeeId, string Status, string DecidedBy, DateTimeOffset DecidedAt);

public interface IOutbox
{
    void Add(ClaimDecided message);
}