using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TwinCourse.Contracts;

namespace TwinCourse.Enrollment.Data;

public sealed class CouponCopy
{
    public Guid CourseId { get; init; }
    public required string Code { get; init; }
    public int PercentOff { get; init; }
}

internal sealed class CouponCopyConfiguration : IEntityTypeConfiguration<CouponCopy>
{
    public void Configure(EntityTypeBuilder<CouponCopy> builder)
    {
        builder.ToTable("coupons");
        builder.HasKey(c => new { c.CourseId, c.Code });
        builder.Property(c => c.Code).HasMaxLength(CouponRules.CodeMaxLength);
    }
}
