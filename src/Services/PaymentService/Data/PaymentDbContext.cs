using Microsoft.EntityFrameworkCore;
using OrderPlatform.PaymentService.Domain;

namespace OrderPlatform.PaymentService.Data;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options)
    {
    }

    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Amount).HasColumnType("decimal(18,2)");
            entity.Property(p => p.Status).HasConversion<string>();
            entity.Property(p => p.TransactionRef).HasMaxLength(100);

            // Idempotency: Unique Index on OrderId
            entity.HasIndex(p => p.OrderId).IsUnique();
        });
    }
}
