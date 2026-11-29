using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TwinCourse.Catalog.Data;

public enum SeatReservationStatus
{
    Reserved,
    Rejected,
    Released
}

public sealed class SeatReservation
{
    public Guid EnrollmentId { get; init; }
    public Guid CourseId { get; init; }
    public SeatReservationStatus Status { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

internal sealed class SeatReservationConfiguration : IEntityTypeConfiguration<SeatReservation>
{
    public void Configure(EntityTypeBuilder<SeatReservation> builder)
    {
        builder.ToTable("seat_reservations");
        builder.HasKey(r => r.EnrollmentId);
        builder.Property(r => r.EnrollmentId).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
    }
}
