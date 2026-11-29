using Microsoft.EntityFrameworkCore;
using Npgsql;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;
using TwinCourse.Monolith.Modules.Catalog;
using TwinCourse.Monolith.Modules.Wallet;
using TwinCourse.Monolith.Shared;
using Wolverine.EntityFrameworkCore;

namespace TwinCourse.Monolith.Modules.Enrollment.Internal;

internal static class EnrollmentEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var enrollments = app.MapGroup("/api/enrollments");

        enrollments.MapPost("/", Enroll);
        enrollments.MapGet("/{id:guid}", GetEnrollment);
    }

    private static async Task<IResult> Enroll(
        EnrollRequest request,
        MonolithDbContext db,
        ICatalogModule catalog,
        IWalletModule wallet,
        IDbContextOutbox<MonolithDbContext> outbox,
        TimeProvider clock,
        CancellationToken ct)
    {
        var errors = EnrollmentRules.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var course = await catalog.FindCourseAsync(request.CourseId, ct);
        if (course is null)
        {
            return Problems.NotFound(ErrorCodes.CourseNotFound, $"Course {request.CourseId} does not exist.");
        }

        var now = clock.GetUtcNow();
        var enrollment = Enrollment.Start(Guid.CreateVersion7(now), request.StudentId, course.Id, course.PriceCredits, now);
        RejectReason? reason;

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            db.Set<Enrollment>().Add(enrollment);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return Problems.Conflict(ErrorCodes.AlreadyEnrolled,
                    $"Student {request.StudentId} already has an active enrollment in course {course.Id}.");
            }

            reason = !await catalog.TryTakeSeatAsync(course.Id, ct) ? RejectReason.CourseFull
                : !await wallet.TryPayForEnrollmentAsync(request.StudentId, course.PriceCredits, enrollment.Id, ct) ? RejectReason.InsufficientCredits
                : null;

            if (reason is null)
            {
                enrollment.Confirm(now);
                await outbox.PublishAsync(new EnrollmentConfirmed(
                    enrollment.Id, enrollment.StudentId, course.Id, course.Title, course.PriceCredits, now));
                await outbox.SaveChangesAndFlushMessagesAsync(ct);
                return Accepted(enrollment);
            }

            await transaction.RollbackAsync(ct);
        }

        db.ChangeTracker.Clear();
        var rejected = Enrollment.Start(enrollment.Id, request.StudentId, course.Id, course.PriceCredits, now);
        rejected.Reject(reason.Value, now);
        db.Set<Enrollment>().Add(rejected);
        await db.SaveChangesAsync(ct);

        return Accepted(rejected);
    }

    private static async Task<IResult> GetEnrollment(Guid id, MonolithDbContext db, CancellationToken ct)
    {
        var enrollment = await db.Set<Enrollment>().AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct);

        return enrollment is null
            ? Problems.NotFound(ErrorCodes.EnrollmentNotFound, $"Enrollment {id} does not exist.")
            : Results.Ok(enrollment.ToResponse());
    }

    private static IResult Accepted(Enrollment enrollment) =>
        Results.Accepted($"/api/enrollments/{enrollment.Id}", enrollment.ToResponse());
}
