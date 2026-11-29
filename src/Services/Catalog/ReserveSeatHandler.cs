using Microsoft.EntityFrameworkCore;
using TwinCourse.Catalog.Data;
using TwinCourse.Messaging;
using Wolverine;

namespace TwinCourse.Catalog;

public static class ReserveSeatHandler
{
    public static async Task Handle(ReserveSeat message, CatalogDbContext db, IMessageContext bus, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var claimed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO catalog.seat_reservations (enrollment_id, course_id, status, created_at, updated_at)
            VALUES ({message.EnrollmentId}, {message.CourseId}, {nameof(SeatReservationStatus.Reserved)}, {now}, {now})
            ON CONFLICT (enrollment_id) DO NOTHING
            """, ct);

        if (claimed == 0)
        {
            var earlier = await db.SeatReservations.AsNoTracking().SingleAsync(r => r.EnrollmentId == message.EnrollmentId, ct);
            await ReplyAsync(bus, message.EnrollmentId, earlier.Status);
            return;
        }

        var seatTaken = await db.Courses
            .Where(c => c.Id == message.CourseId && c.SeatsTaken < c.Capacity)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.SeatsTaken, c => c.SeatsTaken + 1), ct) == 1;

        var status = seatTaken ? SeatReservationStatus.Reserved : SeatReservationStatus.Rejected;
        if (!seatTaken)
        {
            await db.SeatReservations
                .Where(r => r.EnrollmentId == message.EnrollmentId)
                .ExecuteUpdateAsync(set => set.SetProperty(r => r.Status, status), ct);
        }

        await ReplyAsync(bus, message.EnrollmentId, status);
    }

    private static async Task ReplyAsync(IMessageContext bus, Guid enrollmentId, SeatReservationStatus status)
    {
        switch (status)
        {
            case SeatReservationStatus.Reserved:
                await bus.PublishAsync(new SeatReserved(enrollmentId));
                break;
            case SeatReservationStatus.Rejected:
                await bus.PublishAsync(new SeatRejected(enrollmentId));
                break;
        }
    }
}
