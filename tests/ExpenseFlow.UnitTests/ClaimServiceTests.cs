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
        var service = new ClaimService(new FakeRepository(claim), new FakeOutbox());

        var result = await service.GetAsync(claim.Id, userId, isManager, CancellationToken.None);

        Assert.Equal(visible, result is not null);
    }

    [Theory]
    [InlineData("emp-1", false, 1)]  // owner
    [InlineData("emp-2", false, 0)]  // another employee
    [InlineData("mgr-1", true, 1)]   // manager
    public async Task List_EmployeesSeeOnlyTheirOwnClaims(string userId, bool isManager, int expected)
    {
        var service = new ClaimService(new FakeRepository(new ExpenseClaim("emp-1", 500m)), new FakeOutbox());

        var result = await service.ListAsync(userId, isManager, 1, 20, CancellationToken.None);

        Assert.Equal(expected, result.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task List_WithoutUserId_Throws(string? userId)
    {
        var service = new ClaimService(new FakeRepository(new ExpenseClaim("emp-1", 500m)), new FakeOutbox());

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => service.ListAsync(userId!, false, 1, 20, CancellationToken.None));
    }

    [Fact]
    public async Task Approve_AddsMessageToOutbox()
    {
        var claim = new ExpenseClaim("emp-1", 500m);
        var outbox = new FakeOutbox();
        var service = new ClaimService(new FakeRepository(claim), outbox);

        await service.ApproveAsync(claim.Id, "mgr-1", CancellationToken.None);

        var message = Assert.Single(outbox.Messages);
        Assert.Equal(claim.Id, message.ClaimId);
        Assert.Equal("Approved", message.Status);
        Assert.Equal(claim.DecidedAt, message.DecidedAt);
    }

    [Fact]
    public async Task UnknownClaim_ReturnsNullAndSendsNothing()
    {
        var outbox = new FakeOutbox();
        var service = new ClaimService(new FakeRepository(new ExpenseClaim("emp-1", 500m)), outbox);
        var unknown = Guid.NewGuid();

        Assert.Null(await service.GetAsync(unknown, "mgr-1", true, CancellationToken.None));
        Assert.Null(await service.ApproveAsync(unknown, "mgr-1", CancellationToken.None));
        Assert.Null(await service.RejectAsync(unknown, "mgr-1", "Receipt missing", CancellationToken.None));
        Assert.Empty(outbox.Messages);
    }

    private class FakeOutbox : IOutbox
    {
        public List<ClaimDecided> Messages { get; } = [];
        public void Add(ClaimDecided message) => Messages.Add(message);
    }

    private class FakeRepository(ExpenseClaim claim) : IClaimRepository
    {
        public Task AddAsync(ExpenseClaim newClaim, CancellationToken ct) => Task.CompletedTask;
        public Task<ExpenseClaim?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult(claim.Id == id ? claim : null);
        public Task<IReadOnlyList<ExpenseClaim>> ListAllAsync(int page, int pageSize, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ExpenseClaim>>([claim]);
        public Task<IReadOnlyList<ExpenseClaim>> ListByEmployeeAsync(string employeeId, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ExpenseClaim>>(claim.EmployeeId == employeeId ? [claim] : []);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}