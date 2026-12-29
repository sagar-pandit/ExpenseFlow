using ExpenseFlow.Domain;

namespace ExpenseFlow.UnitTests;

public class ExpenseClaimTests
{
    [Fact]
    public void Approve_SubmittedClaim_SetsApproved()
    {
        var claim = new ExpenseClaim("emp-1", 500m);

        claim.Approve("mgr-1");

        Assert.Equal(ClaimStatus.Approved, claim.Status);
        Assert.Equal("mgr-1", claim.DecidedBy);
    }

    [Fact]
    public void Approve_Twice_Throws()
    {
        var claim = new ExpenseClaim("emp-1", 500m);
        claim.Approve("mgr-1");

        Assert.Throws<InvalidOperationException>(() => claim.Approve("mgr-2"));
    }

    [Fact]
    public void Approve_OwnClaim_Throws()
    {
        var claim = new ExpenseClaim("emp-1", 500m);

        Assert.Throws<InvalidOperationException>(() => claim.Approve("emp-1"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_WithInvalidAmount_Throws(int amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExpenseClaim("emp-1", amount));
    }
}