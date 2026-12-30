using ExpenseFlow.Application.Claims;
using ExpenseFlow.Domain;

namespace ExpenseFlow.UnitTests;

public class ClaimServiceTests
{
    [Theory]
    [InlineData("emp-1", false, true)]   // owner
    [InlineData("emp-2", false, false)]  // another employee
    [InlineData("mgr-1", true, true)]    // manager
    public async Task Get_OnlyOwnerOrManagerSeesClaim(string userId, bool isManager, bool visible)
    {
        var claim = new ExpenseClaim("emp-1", 500m);
        var service = new ClaimService(new FakeRepository(claim));

        var result = await service.GetAsync(claim.Id, userId, isManager, CancellationToken.None);

        Assert.Equal(visible, result is not null);
    }

    private class FakeRepository(ExpenseClaim claim) : IClaimRepository
    {
        public Task AddAsync(ExpenseClaim newClaim, CancellationToken ct) => Task.CompletedTask;
        public Task<ExpenseClaim?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult<ExpenseClaim?>(claim);
        public Task<IReadOnlyList<ExpenseClaim>> ListAsync(string? employeeId, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ExpenseClaim>>([claim]);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}