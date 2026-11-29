using Microsoft.EntityFrameworkCore;
using TwinCourse.Wallet;
using TwinCourse.Wallet.Data;
using TwinCourse.Messaging;
using Wolverine;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<WalletDbContext>("wallet-db",
    configureSettings: settings => settings.DisableRetry = true,
    configureDbContextOptions: options => options.UseSnakeCaseNamingConvention());

builder.Host.UseWolverine(options => options.UseTwinCourseMessaging(builder.Configuration, "wallet"));

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<WalletDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapDefaultEndpoints();
app.MapWalletEndpoints();

app.Run();
