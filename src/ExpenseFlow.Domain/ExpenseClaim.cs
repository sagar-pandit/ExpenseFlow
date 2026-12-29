namespace ExpenseFlow.Domain;

public enum ClaimStatus { Submitted, Approved, Rejected }

public class ExpenseClaim
{
    public Guid Id { get; private set;}
    public string EmployeeId { get; private set;}
    public decimal Amount { get; private set;}
    public ClaimStatus Status { get; private set; }
    public string? DecidedBy { get; private set; }
    public string? RejectionReason { get; private set; }

    public ExpenseClaim(string employeeId, decimal amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(employeeId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        Id = Guid.NewGuid();
        EmployeeId = employeeId;
        Amount = amount;
        Status = ClaimStatus.Submitted;
    }

    public void Approve(string managerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managerId);

        if (Status != ClaimStatus.Submitted)
            throw new InvalidOperationException("Only submitted claims can be approved.");

        if (managerId == EmployeeId)
            throw new InvalidOperationException("You cannot approve your own claim.");

        Status = ClaimStatus.Approved;
        DecidedBy = managerId;
    }

    public void Reject(string managerId, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (Status != ClaimStatus.Submitted)
            throw new InvalidOperationException("Only submitted claims can be rejected.");

        if (managerId == EmployeeId)
            throw new InvalidOperationException("You cannot reject your own claim.");

        Status = ClaimStatus.Rejected;
        DecidedBy = managerId;
        RejectionReason = reason;
    }
}