namespace ExpenseFlow.Domain;

public enum ClaimStatus { Submitted, Approved, Rejected }

public class ExpenseClaim
{
    public Guid Id { get; }
    public string EmployeeId { get; }
    public decimal Amount { get; }
    public ClaimStatus Status { get; private set; }
    public string? DecidedBy { get; private set; }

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
}