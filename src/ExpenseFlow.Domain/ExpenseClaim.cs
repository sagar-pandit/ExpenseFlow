namespace ExpenseFlow.Domain;

public enum ClaimStatus { Submitted, Approved, Rejected }

public class ExpenseClaim
{
    public Guid Id { get; private set;}
    public string EmployeeId { get; private set;}
    public decimal Amount { get; private set;}
    /// <summary>Always set for new claims. Null for claims made before submission dates were recorded.</summary>
    public DateTimeOffset? SubmittedAt { get; private set; }
    public ClaimStatus Status { get; private set; }
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? RejectionReason { get; private set; }

    public ExpenseClaim(string employeeId, decimal amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(employeeId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        if (decimal.Round(amount, 2) != amount)
            throw new ArgumentException("Amount can have at most two decimal places.", nameof(amount));

        Id = Guid.NewGuid();
        EmployeeId = employeeId;
        Amount = amount;
        SubmittedAt = DateTimeOffset.UtcNow;
        Status = ClaimStatus.Submitted;
    }

    public void Approve(string managerId)
    {
        EnsureCanBeDecidedBy(managerId);

        Status = ClaimStatus.Approved;
        DecidedBy = managerId;
        DecidedAt = DateTimeOffset.UtcNow;
    }

    public void Reject(string managerId, string reason)
    {
        EnsureCanBeDecidedBy(managerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        Status = ClaimStatus.Rejected;
        DecidedBy = managerId;
        DecidedAt = DateTimeOffset.UtcNow;
        RejectionReason = reason;
    }

    private void EnsureCanBeDecidedBy(string managerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managerId);

        if (Status != ClaimStatus.Submitted)
            throw new DomainException("Only submitted claims can be approved or rejected.");

        if (managerId == EmployeeId)
            throw new DomainException("You cannot approve or reject your own claim.");
    }
}