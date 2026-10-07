using CleanArchitecture.Domain.Entities.LineOperators;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CleanArchitecture.Infrastructure.Persistence.Configurations;

internal sealed class LineOperatorConfiguration : IEntityTypeConfiguration<LineOperator>
{
    public void Configure(EntityTypeBuilder<LineOperator> builder)
    {
        builder.ToTable("LineOperators");

        builder.HasKey(lo => lo.Id);

        builder.Property(lo => lo.Id)
            .ValueGeneratedNever();

        builder.Property(lo => lo.Code)
            .IsRequired()
            .HasMaxLength(10);

        builder.Property(lo => lo.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(lo => lo.IsActive)
            .IsRequired();

        builder.HasIndex(lo => lo.Code)
            .IsUnique()
            .HasDatabaseName("UX_LineOperators_Code");
    }
}
