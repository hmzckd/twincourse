using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TwinCourse.Contracts;

namespace TwinCourse.Catalog.Data;

public sealed class Coupon
{
    public Guid CourseId { get; init; }
    public required string Code { get; init; }
    public int PercentOff { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

internal sealed class CouponConfiguration : IEntityTypeConfiguration<Coupon>
{
    public void Configure(EntityTypeBuilder<Coupon> builder)
    {
        builder.ToTable("coupons", table =>
            table.HasCheckConstraint("ck_coupons_percent_off", $"percent_off BETWEEN 1 AND {CouponRules.MaxPercentOff}"));
        builder.HasKey(c => new { c.CourseId, c.Code });
        builder.Property(c => c.Code).HasMaxLength(CouponRules.CodeMaxLength);
        builder.HasOne<Course>().WithMany().HasForeignKey(c => c.CourseId);
    }
}
