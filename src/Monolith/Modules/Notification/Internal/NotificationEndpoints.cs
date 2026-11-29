using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;

namespace TwinCourse.Monolith.Modules.Notification.Internal;

internal static class NotificationEndpoints
{
    private const int Shown = 50;

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/api/students/{studentId:guid}/notifications", ListNotifications);

    private static async Task<IResult> ListNotifications(Guid studentId, MonolithDbContext db, CancellationToken ct) =>
        Results.Ok(await db.Set<Notification>()
            .AsNoTracking()
            .Where(n => n.StudentId == studentId)
            .OrderByDescending(n => n.Id)
            .Take(Shown)
            .Select(n => new NotificationResponse(n.Id, n.EnrollmentId, n.Message, n.CreatedAt))
            .ToListAsync(ct));
}
