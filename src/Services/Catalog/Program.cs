var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("catalog-db");

var app = builder.Build();

app.MapDefaultEndpoints();

app.Run();
