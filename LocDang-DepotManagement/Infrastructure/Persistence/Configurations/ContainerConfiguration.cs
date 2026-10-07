using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class ContainerConfiguration : IEntityTypeConfiguration<Container>
{
    public void Configure(EntityTypeBuilder<Container> builder)
    {
        builder.ToTable("Containers");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id)
            .ValueGeneratedNever();

        // ContainerNumber value object — stored as single string column
        builder.Property(c => c.Number)
            .IsRequired()
            .HasMaxLength(11)
            .HasColumnName("ContainerNumber")
            .HasConversion(
                v => v.Value,
                v => ContainerNumber.Parse(v));

        builder.HasIndex(c => c.Number)
            .IsUnique()
            .HasDatabaseName("UX_Containers_Number");

        // IsoCode value object
        builder.Property(c => c.IsoCode)
            .IsRequired()
            .HasMaxLength(4)
            .HasColumnName("IsoCode")
            .HasConversion(
                v => v.Value,
                v => IsoCode.Create(v));

        // Enums as string
        builder.Property(c => c.Type)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion<string>();

        builder.Property(c => c.Size)
            .IsRequired()
            .HasMaxLength(10)
            .HasConversion<string>();

        builder.Property(c => c.Condition)
            .IsRequired()
            .HasMaxLength(20)
            .HasConversion<string>();

        // Weight value objects — stored as decimal columns
        builder.Property(c => c.MaxWeight)
            .IsRequired()
            .HasColumnName("MaxWeightKg")
            .HasColumnType("decimal(10,3)")
            .HasConversion(
                v => v.Kilograms,
                v => Weight.Create(v));

        builder.Property(c => c.TareWeight)
            .IsRequired()
            .HasColumnName("TareWeightKg")
            .HasColumnType("decimal(10,3)")
            .HasConversion(
                v => v.Kilograms,
                v => Weight.Create(v));

        builder.Property(c => c.DateOfManufacture)
            .IsRequired();

        // OwnerId — FK to LineOperator (no navigation property on Container, Restrict delete)
        builder.Property(c => c.OwnerId)
            .IsRequired();

        builder.HasOne<Domain.Entities.LineOperators.LineOperator>()
            .WithMany()
            .HasForeignKey(c => c.OwnerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_Containers_LineOperators_OwnerId");

        // OpenStay — one-to-one, ContainerStay is mapped separately
        // Container owns one optional ContainerStay via shadow FK on ContainerStay
        builder.HasOne(c => c.OpenStay)
            .WithOne()
            .HasForeignKey<ContainerStay>("ContainerId")
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_ContainerStays_Containers_ContainerId");
    }
}
