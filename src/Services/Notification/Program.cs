using Microsoft.EntityFrameworkCore;
using TwinCourse.Messaging;
using TwinCourse.Notification;
using TwinCourse.Notification.Data;
using Wolverine;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<NotificationDbContext>("notification-db",
    configureSettings: settings => settings.DisableRetry = true,
    configureDbContextOptions: options => options.UseSnakeCaseNamingConvention());
builder.Host.UseWolverine(options => options.UseTwinCourseMessaging(builder.Configuration, "notification"));

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapDefaultEndpoints();
app.MapNotificationEndpoints();

app.Run();
