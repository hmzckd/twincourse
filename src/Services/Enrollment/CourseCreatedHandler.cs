using Microsoft.EntityFrameworkCore;
using TwinCourse.Enrollment.Data;
using TwinCourse.Messaging;

namespace TwinCourse.Enrollment;

public static class CourseCreatedHandler
{
    public static Task Handle(CourseCreated message, EnrollmentDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO enrollment.courses (id, title, price_credits)
            VALUES ({message.CourseId}, {message.Title}, {message.PriceCredits})
            ON CONFLICT (id) DO NOTHING
            """, ct);
}
