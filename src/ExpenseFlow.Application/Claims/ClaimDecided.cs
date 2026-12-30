namespace ExpenseFlow.Application.Claims;

public record ClaimDecided(
    Guid MessageId, Guid ClaimId, string EmployeeId, string Status, string DecidedBy, DateTimeOffset DecidedAt);

public interface IOutbox
{
    void Add(ClaimDecided message);
}