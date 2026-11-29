using TwinCourse.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("twincourse");

var app = builder.Build();

app.MapDefaultEndpoints();
app.MapGet("/", () => new ServiceInfoResponse("twincourse", "monolith"));

app.Run();
