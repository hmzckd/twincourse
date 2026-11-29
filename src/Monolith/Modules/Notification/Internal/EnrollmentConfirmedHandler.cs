using Microsoft.EntityFrameworkCore;
using TwinCourse.Monolith.Data;
using TwinCourse.Monolith.Modules.Enrollment;

namespace TwinCourse.Monolith.Modules.Notification.Internal;

public static class EnrollmentConfirmedHandler
{
    public static async Task Handle(EnrollmentConfirmed message, MonolithDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var text = $"You are enrolled in \"{message.CourseTitle}\". {message.PriceCredits} credits were charged.";

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO notification.notifications (id, student_id, enrollment_id, message, created_at)
            VALUES ({Guid.CreateVersion7(now)}, {message.StudentId}, {message.EnrollmentId}, {text}, {now})
            ON CONFLICT (enrollment_id) DO NOTHING
            """, ct);
    }
}
