var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("enrollment-db");

var app = builder.Build();

app.MapDefaultEndpoints();

app.Run();
