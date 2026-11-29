var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("notification-db");

var app = builder.Build();

app.MapDefaultEndpoints();

app.Run();
