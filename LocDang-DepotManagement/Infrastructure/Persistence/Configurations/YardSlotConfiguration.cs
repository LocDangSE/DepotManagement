using CleanArchitecture.Domain.Constants.Enums;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class YardSlotConfiguration : IEntityTypeConfiguration<YardSlot>
{
    public void Configure(EntityTypeBuilder<YardSlot> builder)
    {
        builder.ToTable("YardSlots");

        builder.HasKey(ys => ys.Id);

        builder.Property(ys => ys.Id)
            .ValueGeneratedNever();

        // Shadow FK to Block (configured in BlockConfiguration)
        builder.Property<Guid>("BlockId")
            .IsRequired();

        // YardPosition owned
        builder.OwnsOne(ys => ys.Position, pos =>
        {
            pos.Property(p => p.BlockCode)
                .IsRequired()
                .HasMaxLength(20)
                .HasColumnName("Position_BlockCode");

            pos.Property(p => p.Bay)
                .IsRequired()
                .HasColumnName("Position_Bay");

            pos.Property(p => p.Row)
                .IsRequired()
                .HasColumnName("Position_Row");

            pos.Property(p => p.Tier)
                .IsRequired()
                .HasColumnName("Position_Tier");

            pos.Property(p => p.IsVirtual)
                .IsRequired()
                .HasColumnName("Position_IsVirtual");

            pos.HasIndex(p => new { p.BlockCode, p.Bay, p.Row, p.Tier })
                .IsUnique()
                .HasDatabaseName("UX_YardSlots_BlockPosition");
        });

        builder.Property(ys => ys.IsOccupied)
            .IsRequired();

        builder.Property(ys => ys.ContainerId);  // nullable Guid

        builder.Property(ys => ys.OccupiedSize)
            .HasMaxLength(10)
            .HasConversion<string>();
    }
}
