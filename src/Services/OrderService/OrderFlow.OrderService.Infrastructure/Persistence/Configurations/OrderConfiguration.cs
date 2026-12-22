using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderFlow.OrderService.Domain.Entities;

namespace OrderFlow.OrderService.Infrastructure.Persistence.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CustomerName)
            .IsRequired()
            .HasMaxLength(100);
        builder.Property(x => x.Email)
            .IsRequired()
            .HasMaxLength(255);
        builder.Property(x => x.TotalPrice)
            .HasPrecision(18, 2);
        builder.Property(x => x.Sku)
            .IsRequired()
            .HasMaxLength(50);
        builder.Property(x => x.IdempotencyKey)
            .HasMaxLength(100);
        // SQL Server excludes NULLs from this index, so orders without a key are not affected.
        builder.HasIndex(x => x.IdempotencyKey)
            .IsUnique();
        builder.Property(x => x.CancellationReason)
            .HasMaxLength(500);
        builder.Property(x => x.Status)
            .HasConversion<string>()
            // Optimistic concurrency: a cancel and a confirm racing on the same order cannot both win.
            .IsConcurrencyToken();
        // SQL Server drops DateTime.Kind; without this the API returns dates with no "Z".
        builder.Property(x => x.CreatedAt)
            .IsRequired()
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.HasIndex(x => x.CreatedAt);
    }
}
