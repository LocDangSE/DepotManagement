using CleanArchitecture.Domain.Entities.Movements;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class ContainerMovementConfiguration : IEntityTypeConfiguration<ContainerMovement>
{
    public void Configure(EntityTypeBuilder<ContainerMovement> builder)
    {
        builder.ToTable("ContainerMovements");

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.ContainerId).IsRequired();
        builder.Property(m => m.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.OwnsOne(m => m.SourcePosition, pos =>
        {
            pos.Property(p => p.BlockCode).HasMaxLength(20).HasColumnName("Source_BlockCode");
            pos.Property(p => p.Bay).HasColumnName("Source_Bay");
            pos.Property(p => p.Row).HasColumnName("Source_Row");
            pos.Property(p => p.Tier).HasColumnName("Source_Tier");
            pos.Property(p => p.IsVirtual).HasColumnName("Source_IsVirtual");
        });
        builder.OwnsOne(m => m.TargetPosition, pos =>
        {
            pos.Property(p => p.BlockCode).HasMaxLength(20).HasColumnName("Target_BlockCode");
            pos.Property(p => p.Bay).HasColumnName("Target_Bay");
            pos.Property(p => p.Row).HasColumnName("Target_Row");
            pos.Property(p => p.Tier).HasColumnName("Target_Tier");
            pos.Property(p => p.IsVirtual).HasColumnName("Target_IsVirtual");
        });
        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.CompletedAt);
        builder.HasOne<CleanArchitecture.Domain.Entities.Containers.Container>()
            .WithMany()
            .HasForeignKey(m => m.ContainerId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_ContainerMovements_Containers_ContainerId");
    }
}
