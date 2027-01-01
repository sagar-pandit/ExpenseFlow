namespace ExpenseFlow.Infrastructure;

/// <summary>Tells an employee that their claim was decided.</summary>
public class Notification
{
    /// <summary>The decision's MessageId. As the primary key, it stops a duplicate message from notifying twice.</summary>
    public Guid MessageId { get; set; }

    public Guid ClaimId { get; set; }
    public string EmployeeId { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
