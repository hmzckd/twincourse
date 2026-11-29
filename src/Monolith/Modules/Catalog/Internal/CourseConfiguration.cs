using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TwinCourse.Contracts;

namespace TwinCourse.Monolith.Modules.Catalog.Internal;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses", "catalog", table =>
            table.HasCheckConstraint("ck_courses_seats_taken", "seats_taken >= 0 AND seats_taken <= capacity"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Title).HasMaxLength(CourseRules.TitleMaxLength);
        builder.Ignore(c => c.SeatsLeft);
    }
}
