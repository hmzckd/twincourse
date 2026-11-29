using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TwinCourse.Contracts;

namespace TwinCourse.Catalog.Data;

public sealed class Course
{
    public Guid Id { get; init; }
    public required string Title { get; init; }
    public int PriceCredits { get; init; }
    public int Capacity { get; init; }
    public int SeatsTaken { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public CourseResponse ToResponse() => new(Id, Title, PriceCredits, Capacity, Capacity - SeatsTaken);
}

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses", table =>
            table.HasCheckConstraint("ck_courses_seats_taken", "seats_taken >= 0 AND seats_taken <= capacity"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Title).HasMaxLength(CourseRules.TitleMaxLength);
    }
}
