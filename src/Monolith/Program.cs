using JasperFx;
using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;
using TwinCourse.Monolith.Modules.Catalog;
using TwinCourse.Monolith.Modules.Enrollment;
using TwinCourse.Monolith.Modules.Notification;
using TwinCourse.Monolith.Modules.Wallet;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.Postgresql;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<MonolithDbContext>("twincourse",
    configureSettings: settings => settings.DisableRetry = true,
    configureDbContextOptions: options => options.UseSnakeCaseNamingConvention());

builder.Host.UseWolverine(options =>
{
    options.PersistMessagesWithPostgresql(builder.Configuration.GetConnectionString("twincourse")!, "wolverine");
    options.AutoBuildMessageStorageOnStartup = AutoCreate.CreateOrUpdate;
    options.UseEntityFrameworkCoreTransactions();
    options.Policies.AutoApplyTransactions();
    options.Policies.UseDurableLocalQueues();
});

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddCatalogModule();
builder.Services.AddWalletModule();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<MonolithDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapDefaultEndpoints();
app.MapGet("/", () => new ServiceInfoResponse("twincourse", "monolith"));
app.MapCatalogModule();
app.MapWalletModule();
app.MapEnrollmentModule();
app.MapNotificationModule();

app.Run();
