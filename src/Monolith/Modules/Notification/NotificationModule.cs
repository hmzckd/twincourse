using TwinCourse.Monolith.Modules.Notification.Internal;

namespace TwinCourse.Monolith.Modules.Notification;

public static class NotificationModule
{
    public static IEndpointRouteBuilder MapNotificationModule(this IEndpointRouteBuilder app)
    {
        NotificationEndpoints.Map(app);
        return app;
    }
}
