using Microsoft.EntityFrameworkCore;
using TwinCourse.Enrollment.Data;
using TwinCourse.Messaging;

namespace TwinCourse.Enrollment;

public static class CouponCreatedHandler
{
    public static Task Handle(CouponCreated message, EnrollmentDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO enrollment.coupons (course_id, code, percent_off)
            VALUES ({message.CourseId}, {message.Code}, {message.PercentOff})
            ON CONFLICT (course_id, code) DO NOTHING
            """, ct);
}
