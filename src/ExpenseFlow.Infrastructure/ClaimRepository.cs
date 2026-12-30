using ExpenseFlow.Application.Claims;
using ExpenseFlow.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExpenseFlow.Infrastructure;

public class ClaimRepository(ExpenseDbContext db) : IClaimRepository
{
    public async Task AddAsync(ExpenseClaim claim, CancellationToken ct)
    {
        db.Claims.Add(claim);
        await db.SaveChangesAsync(ct);
    }

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    public Task<ExpenseClaim?> GetAsync(Guid id, CancellationToken ct) =>
        db.Claims.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<ExpenseClaim>> ListAsync(int page, int pageSize, CancellationToken ct) =>
        await db.Claims
            .AsNoTracking()
            .OrderByDescending(c => c.SubmittedAt)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
}