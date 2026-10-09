using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class ContainerStayConfiguration : IEntityTypeConfiguration<ContainerStay>
{
    public void Configure(EntityTypeBuilder<ContainerStay> builder)
    {
        builder.ToTable("ContainerStays");

        builder.HasKey(cs => cs.Id);

        builder.Property(cs => cs.Id)
            .ValueGeneratedNever();

        // Shadow FK set up in ContainerConfiguration
        builder.Property<Guid>("ContainerId")
            .IsRequired();
        builder.HasIndex("ContainerId")
            .IsUnique()
            .HasFilter("[Status] <> N'Released'")
            .HasDatabaseName("UX_ContainerStays_OneOpenStay");

        // LineOperator FK (no navigation on stay)
        builder.Property(cs => cs.LineOperatorId)
            .IsRequired();

        builder.HasOne<Domain.Entities.LineOperators.LineOperator>()
            .WithMany()
            .HasForeignKey(cs => cs.LineOperatorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ContainerStays_LineOperators_LineOperatorId");

        // Enums as string
        builder.Property(cs => cs.Grade)
            .IsRequired()
            .HasMaxLength(5)
            .HasConversion<string>();

        builder.Property(cs => cs.Condition)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion<string>();

        builder.Property(cs => cs.Status)
            .IsRequired()
            .HasMaxLength(15)
            .HasConversion<string>();

        // TransportInfo Inbound — owned (complex type flattened)
        builder.OwnsOne(cs => cs.Inbound, inbound =>
        {
            inbound.Property(t => t.Kind)
                .IsRequired()
                .HasMaxLength(15)
                .HasColumnName("Inbound_Kind")
                .HasConversion<string>();

            inbound.Property(t => t.Reference)
                .IsRequired()
                .HasMaxLength(100)
                .HasColumnName("Inbound_Reference");

            inbound.Property(t => t.OccurredOn)
                .IsRequired()
                .HasColumnName("Inbound_OccurredOn");
        });

        // TransportInfo Outbound — optional owned
        builder.OwnsOne(cs => cs.Outbound, outbound =>
        {
            outbound.Property(t => t.Kind)
                .HasMaxLength(15)
                .HasColumnName("Outbound_Kind")
                .HasConversion<string>();

            outbound.Property(t => t.Reference)
                .HasMaxLength(100)
                .HasColumnName("Outbound_Reference");

            outbound.Property(t => t.OccurredOn)
                .HasColumnName("Outbound_OccurredOn");
        });

        // YardPosition CurrentPosition — owned (nullable)
        builder.OwnsOne(cs => cs.CurrentPosition, pos =>
        {
            pos.Property(p => p.BlockCode)
                .HasMaxLength(20)
                .HasColumnName("CurrentPosition_BlockCode");

            pos.Property(p => p.Bay)
                .HasColumnName("CurrentPosition_Bay");

            pos.Property(p => p.Row)
                .HasColumnName("CurrentPosition_Row");

            pos.Property(p => p.Tier)
                .HasColumnName("CurrentPosition_Tier");

            pos.Property(p => p.IsVirtual)
                .HasColumnName("CurrentPosition_IsVirtual");
        });

        // PositionHistory — collection of YardPosition VO stored in separate table
        builder.OwnsMany(cs => cs.PositionHistory, pos =>
        {
            pos.ToTable("ContainerStayPositionHistory");

            pos.WithOwner().HasForeignKey("ContainerStayId");

            pos.Property<int>("Id").ValueGeneratedOnAdd();
            pos.HasKey("Id");

            pos.Property(p => p.BlockCode)
                .IsRequired()
                .HasMaxLength(20);

            pos.Property(p => p.Bay)
                .IsRequired();

            pos.Property(p => p.Row)
                .IsRequired();

            pos.Property(p => p.Tier)
                .IsRequired();

            pos.Property(p => p.IsVirtual)
                .IsRequired();
        });
        builder.Navigation(cs => cs.PositionHistory)
            .HasField("positionHistory")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
