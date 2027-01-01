using ExpenseFlow.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExpenseFlow.Infrastructure;

public class ExpenseDbContext(DbContextOptions<ExpenseDbContext> options) : DbContext(options)
{
    // User IDs are the token's "sub": up to 255 characters and case-sensitive, so compare them exactly.
    private const int UserIdLength = 255;
    private const string UserIdCollation = "Latin1_General_100_BIN2";

    public DbSet<ExpenseClaim> Claims => Set<ExpenseClaim>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ExpenseClaim>(claim =>
        {
            claim.HasKey(c => c.Id);
            claim.Property(c => c.Id).ValueGeneratedNever();
            claim.Property(c => c.EmployeeId).HasMaxLength(UserIdLength).UseCollation(UserIdCollation);
            claim.Property(c => c.Amount).HasPrecision(18, 2);
            claim.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            claim.Property(c => c.DecidedBy).HasMaxLength(UserIdLength).UseCollation(UserIdCollation);
            claim.Property(c => c.RejectionReason).HasMaxLength(500);
            claim.HasIndex(c => c.EmployeeId);
            claim.Property<byte[]>("RowVersion").IsRowVersion();
        });

        modelBuilder.Entity<OutboxMessage>(message =>
        {
            message.Property(m => m.Id).ValueGeneratedNever();
            message.HasIndex(m => m.SentAt);
            message.HasIndex(m => m.NextAttemptAt).HasFilter("[SentAt] IS NULL AND [FailedAt] IS NULL");
        });

        modelBuilder.Entity<Notification>(notification =>
        {
            notification.HasKey(n => n.MessageId);
            notification.Property(n => n.MessageId).ValueGeneratedNever();
            notification.Property(n => n.EmployeeId).HasMaxLength(UserIdLength).UseCollation(UserIdCollation);
            notification.Property(n => n.Text).HasMaxLength(500);
        });
    }
}