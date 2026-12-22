using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using OrderFlow.NotificationService.Domain.Entities;

namespace OrderFlow.NotificationService.Infrastructure.Persistence.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderId).IsRequired();
        builder.HasIndex(x => x.OrderId).IsUnique();
        builder.Property(x => x.Email).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>();
        // SQL Server drops DateTime.Kind; without this the API returns dates with no "Z".
        builder.Property(x => x.CreatedAt).IsRequired()
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(x => x.SentAt)
            .HasConversion(v => v, v => v == null ? null : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));
        builder.ToTable("Notifications");
    }
}
