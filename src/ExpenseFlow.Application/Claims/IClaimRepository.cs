using ExpenseFlow.Domain;

namespace ExpenseFlow.Application.Claims;

public interface IClaimRepository
{
    Task AddAsync(ExpenseClaim claim, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
    Task<ExpenseClaim?> GetAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<ExpenseClaim>> ListAsync(string? employeeId, int page, int pageSize, CancellationToken ct);
}