using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace OrderFlow.InventoryService.API.Data;

public class Product
{
    public required string Sku { get; init; }
    public required string Name { get; init; }
    public decimal UnitPrice { get; init; }
    public int Available { get; set; }
}

public class StockReservation
{
    public Guid OrderId { get; init; }
    public required string Sku { get; init; }
    public int Quantity { get; init; }
    public bool Released { get; set; }
}

public class InventoryDbContext : DbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockReservation> Reservations => Set<StockReservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(builder =>
        {
            // The database itself refuses negative stock, whatever the code does.
            builder.ToTable("Products", t => t.HasCheckConstraint("CK_Products_Available", "[Available] >= 0"));
            builder.HasKey(x => x.Sku);
            builder.Property(x => x.Sku).HasMaxLength(50);
            builder.Property(x => x.Name).HasMaxLength(100);
            builder.Property(x => x.UnitPrice).HasPrecision(18, 2);
            builder.HasData(
                new Product { Sku = "KEYBOARD", Name = "Mechanical keyboard", UnitPrice = 149.99m, Available = 500 },
                new Product { Sku = "MOUSE", Name = "Wireless mouse", UnitPrice = 59.50m, Available = 500 },
                new Product { Sku = "CONSOLE", Name = "Retro console (limited edition)", UnitPrice = 320.00m, Available = 3 });
        });

        modelBuilder.Entity<StockReservation>(builder =>
        {
            builder.ToTable("StockReservations");
            builder.HasKey(x => x.OrderId);
            builder.Property(x => x.OrderId).ValueGeneratedNever();
            builder.Property(x => x.Sku).HasMaxLength(50);
        });

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
