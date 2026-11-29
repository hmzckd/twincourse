using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TwinCourse.Contracts;

namespace TwinCourse.Enrollment.Data;

public sealed class Enrollment
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public Guid CourseId { get; init; }
    public int PriceCredits { get; init; }
    public EnrollmentStatus Status { get; init; }
    public RejectReason? RejectReason { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }

    public EnrollmentResponse ToResponse() =>
        new(Id, StudentId, CourseId, PriceCredits, Status, RejectReason, CreatedAt);
}

internal sealed class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("enrollments");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.RejectReason).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(e => new { e.StudentId, e.CourseId })
            .IsUnique()
            .HasFilter("status IN ('Pending', 'Confirmed')")
            .HasDatabaseName("ux_enrollments_active_student_course");
    }
}
