using Microsoft.EntityFrameworkCore;
using TwinCourse.Catalog;
using TwinCourse.Catalog.Data;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<CatalogDbContext>("catalog-db",
    configureSettings: settings => settings.DisableRetry = true,
    configureDbContextOptions: options => options.UseSnakeCaseNamingConvention());

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapDefaultEndpoints();
app.MapCourseEndpoints();

app.Run();
