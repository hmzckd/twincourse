using Microsoft.EntityFrameworkCore;
using Npgsql;
using TwinCourse.Contracts;
using TwinCourse.Enrollment.Data;
using TwinCourse.Messaging;
using TwinCourse.ServiceDefaults;
using Wolverine.EntityFrameworkCore;

namespace TwinCourse.Enrollment;

public static class EnrollmentEndpoints
{
    public static void MapEnrollmentEndpoints(this IEndpointRouteBuilder app)
    {
        var enrollments = app.MapGroup("/api/enrollments");

        enrollments.MapPost("/", Enroll);
        enrollments.MapGet("/{id:guid}", GetEnrollment);
    }

    private static async Task<IResult> Enroll(
        EnrollRequest request, IDbContextOutbox<EnrollmentDbContext> outbox, TimeProvider clock, CancellationToken ct)
    {
        var errors = EnrollmentRules.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var db = outbox.DbContext;
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.CourseId, ct);
        if (course is null)
        {
            return Problems.NotFound(ErrorCodes.CourseNotFound, $"Course {request.CourseId} does not exist.");
        }

        var now = clock.GetUtcNow();
        var enrollment = new Data.Enrollment
        {
            Id = Guid.CreateVersion7(now),
            StudentId = request.StudentId,
            CourseId = course.Id,
            PriceCredits = course.PriceCredits,
            Status = EnrollmentStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Enrollments.Add(enrollment);
        await outbox.PublishAsync(new ReserveSeat(enrollment.Id, course.Id));
        try
        {
            await outbox.SaveChangesAndFlushMessagesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Problems.Conflict(ErrorCodes.AlreadyEnrolled,
                $"Student {request.StudentId} already has an active enrollment in course {course.Id}.");
        }

        return Results.Accepted($"/api/enrollments/{enrollment.Id}", enrollment.ToResponse());
    }

    private static async Task<IResult> GetEnrollment(Guid id, EnrollmentDbContext db, CancellationToken ct)
    {
        var enrollment = await db.Enrollments.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct);

        return enrollment is null
            ? Problems.NotFound(ErrorCodes.EnrollmentNotFound, $"Enrollment {id} does not exist.")
            : Results.Ok(enrollment.ToResponse());
    }
}
