using ExpenseFlow.Domain;

namespace ExpenseFlow.Application.Claims;

public record ClaimDto(
    Guid Id,
    string EmployeeId,
    decimal Amount,
    string Status,
    DateTimeOffset? SubmittedAt,
    string? DecidedBy,
    DateTimeOffset? DecidedAt,
    string? RejectionReason)
{
    public static ClaimDto From(ExpenseClaim claim) =>
        new(claim.Id, claim.EmployeeId, claim.Amount, claim.Status.ToString(),
            claim.SubmittedAt, claim.DecidedBy, claim.DecidedAt, claim.RejectionReason);
}

public class ClaimService(IClaimRepository repository, IOutbox outbox)
{
    public async Task<ClaimDto> SubmitAsync(string employeeId, decimal amount, CancellationToken ct)
    {
        var claim = new ExpenseClaim(employeeId, amount);
        await repository.AddAsync(claim, ct);
        return ClaimDto.From(claim);
    }

    public async Task<ClaimDto?> GetAsync(Guid id, string userId, bool isManager, CancellationToken ct)
    {
        var claim = await repository.GetAsync(id, ct);
        if (claim is null || (!isManager && claim.EmployeeId != userId))
            return null;

        return ClaimDto.From(claim);
    }

    public async Task<IReadOnlyList<ClaimDto>> ListAsync(
        string userId, bool isManager, int page, int pageSize, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var claims = isManager
            ? await repository.ListAllAsync(page, pageSize, ct)
            : await repository.ListByEmployeeAsync(userId, page, pageSize, ct);
        return claims.Select(ClaimDto.From).ToList();
    }

    public async Task<ClaimDto?> ApproveAsync(Guid id, string managerId, CancellationToken ct)
    {
        var claim = await repository.GetAsync(id, ct);
        if (claim is null) return null;

        claim.Approve(managerId);
        outbox.Add(DecisionOf(claim));
        await repository.SaveAsync(ct);
        return ClaimDto.From(claim);
    }

    public async Task<ClaimDto?> RejectAsync(Guid id, string managerId, string reason, CancellationToken ct)
    {
        var claim = await repository.GetAsync(id, ct);
        if (claim is null) return null;

        claim.Reject(managerId, reason);
        outbox.Add(DecisionOf(claim));
        await repository.SaveAsync(ct);
        return ClaimDto.From(claim);
    }

    private static ClaimDecided DecisionOf(ExpenseClaim claim) =>
    new(Guid.NewGuid(), claim.Id, claim.EmployeeId, claim.Status.ToString(), claim.DecidedBy!, claim.DecidedAt!.Value);
}