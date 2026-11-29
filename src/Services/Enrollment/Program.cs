using Microsoft.EntityFrameworkCore;
using TwinCourse.Enrollment;
using TwinCourse.Enrollment.Data;
using TwinCourse.Messaging;
using Wolverine;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<EnrollmentDbContext>("enrollment-db",
    configureSettings: settings => settings.DisableRetry = true,
    configureDbContextOptions: options => options.UseSnakeCaseNamingConvention());
builder.Host.UseWolverine(options => options.UseTwinCourseMessaging(builder.Configuration, "enrollment"));

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<EnrollmentDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapDefaultEndpoints();
app.MapEnrollmentEndpoints();

app.Run();
