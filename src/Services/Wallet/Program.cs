var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("wallet-db");

var app = builder.Build();

app.MapDefaultEndpoints();

app.Run();
