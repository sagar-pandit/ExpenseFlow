using ExpenseFlow.Domain;

namespace ExpenseFlow.Application.Claims;

public record ClaimDto(Guid Id, string EmployeeId, decimal Amount, string Status)
{
    public static ClaimDto From(ExpenseClaim claim) =>
        new(claim.Id, claim.EmployeeId, claim.Amount, claim.Status.ToString());
}

public class ClaimService(IClaimRepository repository)
{
    public async Task<ClaimDto> SubmitAsync(string employeeId, decimal amount, CancellationToken ct)
    {
        var claim = new ExpenseClaim(employeeId, amount);
        await repository.AddAsync(claim, ct);
        return ClaimDto.From(claim);
    }

    public async Task<ClaimDto?> GetAsync(Guid id, CancellationToken ct)
    {
        var claim = await repository.GetAsync(id, ct);
        return claim is null ? null : ClaimDto.From(claim);
    }

    public async Task<IReadOnlyList<ClaimDto>> ListAsync(int page, int pageSize, CancellationToken ct)
    {
        var claims = await repository.ListAsync(page, pageSize, ct);
        return claims.Select(ClaimDto.From).ToList();
    }
}