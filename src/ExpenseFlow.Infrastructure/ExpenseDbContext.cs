using ExpenseFlow.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExpenseFlow.Infrastructure;

public class ExpenseDbContext(DbContextOptions<ExpenseDbContext> options) : DbContext(options)
{
    public DbSet<ExpenseClaim> Claims => Set<ExpenseClaim>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ExpenseClaim>(claim =>
        {
            claim.HasKey(c => c.Id);
            claim.Property(c => c.Id).ValueGeneratedNever();
            claim.Property(c => c.EmployeeId).HasMaxLength(100);
            claim.Property(c => c.Amount).HasPrecision(18, 2);
            claim.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            claim.Property(c => c.DecidedBy).HasMaxLength(100);
            claim.Property(c => c.RejectionReason).HasMaxLength(500);
            claim.HasIndex(c => c.EmployeeId);
            claim.Property<byte[]>("RowVersion").IsRowVersion();
        });
    }
}