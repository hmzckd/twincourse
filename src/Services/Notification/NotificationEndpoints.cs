using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Notification.Data;

namespace TwinCourse.Notification;

public static class NotificationEndpoints
{
    private const int Shown = 50;

    public static void MapNotificationEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/students/{studentId:guid}/notifications", ListNotifications);

    private static async Task<IResult> ListNotifications(Guid studentId, NotificationDbContext db, CancellationToken ct) =>
        Results.Ok(await db.Notifications
            .AsNoTracking()
            .Where(n => n.StudentId == studentId)
            .OrderByDescending(n => n.Id)
            .Take(Shown)
            .Select(n => new NotificationResponse(n.Id, n.EnrollmentId, n.Message, n.CreatedAt))
            .ToListAsync(ct));
}
