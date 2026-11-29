using TwinCourse.Contracts;
using TwinCourse.Gateway;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddReverseProxy()
    .LoadFromMemory(GatewayRoutes.Routes, GatewayRoutes.Clusters)
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.MapDefaultEndpoints();
app.MapGet("/", () => new ServiceInfoResponse("twincourse", "services"));
app.MapReverseProxy();

app.Run();
