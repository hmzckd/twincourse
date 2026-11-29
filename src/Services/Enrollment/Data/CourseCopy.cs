using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TwinCourse.Enrollment.Data;

public sealed class CourseCopy
{
    public Guid Id { get; init; }
    public required string Title { get; init; }
    public int PriceCredits { get; init; }
}

internal sealed class CourseCopyConfiguration : IEntityTypeConfiguration<CourseCopy>
{
    public void Configure(EntityTypeBuilder<CourseCopy> builder)
    {
        builder.ToTable("courses");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Title).HasMaxLength(200);
    }
}
