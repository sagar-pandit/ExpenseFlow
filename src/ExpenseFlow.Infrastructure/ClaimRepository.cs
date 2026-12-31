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

    public async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new DomainException("This claim was changed by someone else. Reload and try again.");
        }
    }

    public Task<ExpenseClaim?> GetAsync(Guid id, CancellationToken ct) =>
        db.Claims.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<IReadOnlyList<ExpenseClaim>> ListAllAsync(int page, int pageSize, CancellationToken ct) =>
        ToPageAsync(db.Claims, page, pageSize, ct);

    public Task<IReadOnlyList<ExpenseClaim>> ListByEmployeeAsync(
        string employeeId, int page, int pageSize, CancellationToken ct) =>
        ToPageAsync(db.Claims.Where(c => c.EmployeeId == employeeId), page, pageSize, ct);

    private static async Task<IReadOnlyList<ExpenseClaim>> ToPageAsync(
        IQueryable<ExpenseClaim> query, int page, int pageSize, CancellationToken ct) =>
        await query
            .AsNoTracking()
            .OrderByDescending(c => c.SubmittedAt)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
}