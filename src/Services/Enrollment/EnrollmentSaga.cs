using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Enrollment.Data;
using TwinCourse.Messaging;
using Wolverine;

namespace TwinCourse.Enrollment;

public static class SeatReservedHandler
{
    public static async Task Handle(SeatReserved message, EnrollmentDbContext db, IMessageContext bus, CancellationToken ct)
    {
        var enrollment = await db.Enrollments.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == message.EnrollmentId && e.Status == EnrollmentStatus.Pending, ct);
        if (enrollment is null)
        {
            return;
        }

        await bus.PublishAsync(new DebitCredits(enrollment.Id, enrollment.StudentId, enrollment.PriceCredits));
    }
}

public static class CreditsDebitedHandler
{
    public static async Task Handle(CreditsDebited message, EnrollmentDbContext db, IMessageContext bus, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!await EnrollmentStatusChange.FinishAsync(db, message.EnrollmentId, EnrollmentStatus.Confirmed, null, now, ct))
        {
            return;
        }

        var confirmed = await db.Enrollments.AsNoTracking()
            .Where(e => e.Id == message.EnrollmentId)
            .Join(db.Courses, e => e.CourseId, c => c.Id, (e, c) => new { e.StudentId, e.CourseId, c.Title, e.PriceCredits })
            .SingleAsync(ct);

        await bus.PublishAsync(new EnrollmentConfirmed(
            message.EnrollmentId, confirmed.StudentId, confirmed.CourseId, confirmed.Title, confirmed.PriceCredits, now));
    }
}

public static class SeatRejectedHandler
{
    public static async Task Handle(SeatRejected message, EnrollmentDbContext db, TimeProvider clock, CancellationToken ct) =>
        await EnrollmentStatusChange.FinishAsync(db, message.EnrollmentId, EnrollmentStatus.Rejected, RejectReason.CourseFull, clock.GetUtcNow(), ct);
}

public static class DebitRejectedHandler
{
    public static async Task Handle(DebitRejected message, EnrollmentDbContext db, IMessageContext bus, TimeProvider clock, CancellationToken ct)
    {
        if (!await EnrollmentStatusChange.FinishAsync(db, message.EnrollmentId, EnrollmentStatus.Rejected, RejectReason.InsufficientCredits, clock.GetUtcNow(), ct))
        {
            return;
        }

        await bus.PublishAsync(new ReleaseSeat(message.EnrollmentId));
    }
}

public static class EnrollmentStatusChange
{
    public static async Task<bool> FinishAsync(
        EnrollmentDbContext db, Guid enrollmentId, EnrollmentStatus status, RejectReason? reason, DateTimeOffset now, CancellationToken ct) =>
        await db.Enrollments
            .Where(e => e.Id == enrollmentId && e.Status == EnrollmentStatus.Pending)
            .ExecuteUpdateAsync(set => set
                .SetProperty(e => e.Status, status)
                .SetProperty(e => e.RejectReason, reason)
                .SetProperty(e => e.UpdatedAt, now), ct) == 1;
}
