using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;
using TwinCourse.Monolith.Modules.Catalog;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<MonolithDbContext>("twincourse",
    configureDbContextOptions: options => options.UseSnakeCaseNamingConvention());

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);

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

app.Run();
