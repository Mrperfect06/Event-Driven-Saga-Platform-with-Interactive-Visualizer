using Microsoft.EntityFrameworkCore;
using OrderPlatform.InventoryService.Domain;

namespace OrderPlatform.InventoryService.Data;

public class InventoryDbContext : DbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(200);
            entity.Property(p => p.SKU).IsRequired().HasMaxLength(50);
            entity.Property(p => p.Price).HasColumnType("decimal(18,2)");
            entity.Property(p => p.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<StockReservation>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Status).HasConversion<string>();
        });

        // Seed 5 premium products
        var product1Id = Guid.Parse("1a58dfeb-6421-4f36-a36c-94cf219d363b");
        var product2Id = Guid.Parse("2b68dfeb-6421-4f36-a36c-94cf219d363c");
        var product3Id = Guid.Parse("3c78dfeb-6421-4f36-a36c-94cf219d363d");
        var product4Id = Guid.Parse("4d88dfeb-6421-4f36-a36c-94cf219d363e");
        var product5Id = Guid.Parse("5e98dfeb-6421-4f36-a36c-94cf219d363f");

        modelBuilder.Entity<Product>().HasData(
            new Product { Id = product1Id, Name = "Premium Laptop", SKU = "LAP-PREM-001", AvailableStock = 50, ReservedStock = 0, Price = 999.00m },
            new Product { Id = product2Id, Name = "Super Smartphone", SKU = "PHN-SUPER-002", AvailableStock = 100, ReservedStock = 0, Price = 699.00m },
            new Product { Id = product3Id, Name = "Noise-Cancelling Headphones", SKU = "AUD-NOISE-003", AvailableStock = 150, ReservedStock = 0, Price = 149.00m },
            new Product { Id = product4Id, Name = "Ultra Tablet", SKU = "TAB-ULTRA-004", AvailableStock = 80, ReservedStock = 0, Price = 499.00m },
            new Product { Id = product5Id, Name = "Smart Fitness Watch", SKU = "WCH-SMART-005", AvailableStock = 120, ReservedStock = 0, Price = 299.00m }
        );
    }
}
