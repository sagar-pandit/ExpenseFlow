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
        Assert.NotNull(claim.DecidedAt);
    }

    [Fact]
    public void Approve_Twice_Throws()
    {
        var claim = new ExpenseClaim("emp-1", 500m);
        claim.Approve("mgr-1");

        Assert.Throws<DomainException>(() => claim.Approve("mgr-2"));
    }

    [Fact]
    public void Approve_OwnClaim_Throws()
    {
        var claim = new ExpenseClaim("emp-1", 500m);

        Assert.Throws<DomainException>(() => claim.Approve("emp-1"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Create_WithInvalidAmount_Throws(int amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExpenseClaim("emp-1", amount));
    }

    [Fact]
    public void Reject_SubmittedClaim_SetsRejectedWithReason()
    {
        var claim = new ExpenseClaim("emp-1", 500m);

        claim.Reject("mgr-1", "Receipt missing");

        Assert.Equal(ClaimStatus.Rejected, claim.Status);
        Assert.Equal("mgr-1", claim.DecidedBy);
        Assert.Equal("Receipt missing", claim.RejectionReason);
        Assert.NotNull(claim.DecidedAt);
    }

    [Fact]
    public void Create_WithMoreThanTwoDecimals_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ExpenseClaim("emp-1", 10.005m));
    }

    [Fact]
    public void Reject_ApprovedClaim_Throws()
    {
        var claim = new ExpenseClaim("emp-1", 500m);
        claim.Approve("mgr-1");

        Assert.Throws<DomainException>(() => claim.Reject("mgr-2", "Too late"));
    }

    [Fact]
    public void Reject_OwnClaim_Throws()
    {
        var claim = new ExpenseClaim("emp-1", 500m);

        Assert.Throws<DomainException>(() => claim.Reject("emp-1", "Changed my mind"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_WithoutReason_Throws(string reason)
    {
        var claim = new ExpenseClaim("emp-1", 500m);

        Assert.Throws<ArgumentException>(() => claim.Reject("mgr-1", reason));
    }
}