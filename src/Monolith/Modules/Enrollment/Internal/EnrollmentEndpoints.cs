using Microsoft.EntityFrameworkCore;
using Npgsql;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;
using TwinCourse.Monolith.Modules.Catalog;
using TwinCourse.Monolith.Modules.Wallet;
using TwinCourse.ServiceDefaults;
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

        var price = course.PriceCredits;
        if (request.CouponCode is not null)
        {
            var percentOff = await catalog.FindCouponPercentOffAsync(course.Id, request.CouponCode, ct);
            if (percentOff is null)
            {
                return Problems.NotFound(ErrorCodes.CouponNotFound, $"Course {course.Id} has no coupon {request.CouponCode}.");
            }

            price = CouponRules.DiscountedPrice(course.PriceCredits, percentOff.Value);
        }

        var now = clock.GetUtcNow();
        var enrollment = Enrollment.Start(Guid.CreateVersion7(now), request.StudentId, course.Id, price, now);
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
                : !await wallet.TryPayForEnrollmentAsync(request.StudentId, price, enrollment.Id, ct) ? RejectReason.InsufficientCredits
                : null;

            if (reason is null)
            {
                enrollment.Confirm(now);
                await outbox.PublishAsync(new EnrollmentConfirmed(
                    enrollment.Id, enrollment.StudentId, course.Id, course.Title, price, now));
                await outbox.SaveChangesAndFlushMessagesAsync(ct);
                return Accepted(enrollment);
            }

            await transaction.RollbackAsync(ct);
        }

        db.ChangeTracker.Clear();
        var rejected = Enrollment.Start(enrollment.Id, request.StudentId, course.Id, price, now);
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
