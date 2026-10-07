using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class BlockConfiguration : IEntityTypeConfiguration<Block>
{
    public void Configure(EntityTypeBuilder<Block> builder)
    {
        builder.ToTable("Blocks");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.Id)
            .ValueGeneratedNever();

        builder.Property(b => b.Code)
            .IsRequired()
            .HasMaxLength(20);

        builder.HasIndex(b => b.Code)
            .IsUnique()
            .HasDatabaseName("UX_Blocks_Code");

        builder.Property(b => b.Type)
            .IsRequired()
            .HasMaxLength(10)
            .HasConversion<string>();

        builder.Property(b => b.OddBayCount)
            .IsRequired();

        builder.Property(b => b.RowCount)
            .IsRequired();

        builder.Property(b => b.MaxTier)
            .IsRequired();

        builder.Property(b => b.IsVirtual)
            .IsRequired();

        builder.Property(b => b.VirtualCapacity);

        // YardSlot collection — separate table
        builder.HasMany(b => b.Slots)
            .WithOne()
            .HasForeignKey("BlockId")
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("FK_YardSlots_Blocks_BlockId");

        // VirtualContainerIds — IReadOnlyCollection<Guid> backed by List<Guid> field
        // Use primitive collection via backing field with explicit field access
        builder.PrimitiveCollection<List<Guid>>("virtualContainerIds")
            .HasField("virtualContainerIds")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasColumnName("VirtualContainerIds");
    }
}
