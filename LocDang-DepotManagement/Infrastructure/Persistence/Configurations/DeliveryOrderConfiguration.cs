using CleanArchitecture.Domain.Entities.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class DeliveryOrderConfiguration : IEntityTypeConfiguration<DeliveryOrder>
{
    public void Configure(EntityTypeBuilder<DeliveryOrder> builder)
    {
        builder.ToTable("DeliveryOrders");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id)
            .ValueGeneratedNever();

        builder.Property(d => d.OrderNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.HasIndex(d => d.OrderNumber)
            .IsUnique()
            .HasDatabaseName("UX_DeliveryOrders_OrderNumber");

        // LineOperator FK
        builder.Property(d => d.LineOperatorId)
            .IsRequired();

        builder.HasOne<Domain.Entities.LineOperators.LineOperator>()
            .WithMany()
            .HasForeignKey(d => d.LineOperatorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_DeliveryOrders_LineOperators_LineOperatorId");

        builder.Property(d => d.ExpiryDate)
            .IsRequired();

        // Customer value object — flattened
        builder.OwnsOne(d => d.Customer, customer =>
        {
            customer.Property(c => c.TaxCode)
                .IsRequired()
                .HasMaxLength(20)
                .HasColumnName("Customer_TaxCode");

            customer.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(200)
                .HasColumnName("Customer_Name");
        });

        // VesselVoyage value object — flattened
        builder.OwnsOne(d => d.ExportVesselVoyage, vv =>
        {
            vv.Property(v => v.Vessel)
                .IsRequired()
                .HasMaxLength(100)
                .HasColumnName("ExportVessel");

            vv.Property(v => v.Voyage)
                .IsRequired()
                .HasMaxLength(50)
                .HasColumnName("ExportVoyage");
        });

        // Items collection
        builder.HasMany(d => d.Items)
            .WithOne()
            .HasForeignKey("DeliveryOrderId")
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_DeliveryOrderItems_DeliveryOrders_DeliveryOrderId");
    }
}
