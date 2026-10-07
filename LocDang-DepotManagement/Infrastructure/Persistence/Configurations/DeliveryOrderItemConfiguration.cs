using CleanArchitecture.Domain.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class DeliveryOrderItemConfiguration : IEntityTypeConfiguration<DeliveryOrderItem>
{
    public void Configure(EntityTypeBuilder<DeliveryOrderItem> builder)
    {
        builder.ToTable("DeliveryOrderItems");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Id)
            .ValueGeneratedNever();

        // Shadow FK to DeliveryOrder (configured in DeliveryOrderConfiguration)
        builder.Property<Guid>("DeliveryOrderId")
            .IsRequired();

        builder.Property(i => i.ContainerType)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion<string>();

        builder.Property(i => i.ContainerSize)
            .IsRequired()
            .HasMaxLength(10)
            .HasConversion<string>();

        builder.Property(i => i.Quantity)
            .IsRequired();

        builder.Property(i => i.ReleasedQuantity)
            .IsRequired();

        // Composite unique: one row per (DeliveryOrderId, ContainerType, ContainerSize)
        builder.HasIndex("DeliveryOrderId", nameof(DeliveryOrderItem.ContainerType), nameof(DeliveryOrderItem.ContainerSize))
            .IsUnique()
            .HasDatabaseName("UX_DeliveryOrderItems_OrderTypeSize");
    }
}
