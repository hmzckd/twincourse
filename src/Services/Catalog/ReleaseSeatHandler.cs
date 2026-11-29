using Microsoft.EntityFrameworkCore;
using TwinCourse.Catalog.Data;
using TwinCourse.Messaging;

namespace TwinCourse.Catalog;

public static class ReleaseSeatHandler
{
    public static async Task Handle(ReleaseSeat message, CatalogDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var released = await db.SeatReservations
            .Where(r => r.EnrollmentId == message.EnrollmentId && r.Status == SeatReservationStatus.Reserved)
            .ExecuteUpdateAsync(set => set
                .SetProperty(r => r.Status, SeatReservationStatus.Released)
                .SetProperty(r => r.UpdatedAt, clock.GetUtcNow()), ct) == 1;
        if (!released)
        {
            return;
        }

        var courseId = await db.SeatReservations
            .Where(r => r.EnrollmentId == message.EnrollmentId)
            .Select(r => r.CourseId)
            .SingleAsync(ct);

        await db.Courses
            .Where(c => c.Id == courseId)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.SeatsTaken, c => c.SeatsTaken - 1), ct);
    }
}
