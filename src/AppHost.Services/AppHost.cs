var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres").WithArgs("-c", "max_connections=300");
var rabbitmq = builder.AddRabbitMQ("rabbitmq").WithManagementPlugin();

var catalog = AddService<Projects.TwinCourse_Catalog>("catalog");
var wallet = AddService<Projects.TwinCourse_Wallet>("wallet");
var enrollment = AddService<Projects.TwinCourse_Enrollment>("enrollment");
var notification = AddService<Projects.TwinCourse_Notification>("notification");

builder.AddProject<Projects.TwinCourse_Gateway>("gateway")
    .WithReference(catalog).WaitFor(catalog)
    .WithReference(wallet).WaitFor(wallet)
    .WithReference(enrollment).WaitFor(enrollment)
    .WithReference(notification).WaitFor(notification)
    .WithHttpHealthCheck("/health");

builder.Build().Run();

IResourceBuilder<ProjectResource> AddService<TProject>(string name) where TProject : IProjectMetadata, new()
{
    var database = postgres.AddDatabase($"{name}-db", databaseName: name);

    return builder.AddProject<TProject>(name)
        .WithReference(database).WaitFor(database)
        .WithReference(rabbitmq).WaitFor(rabbitmq)
        .WithHttpHealthCheck("/health");
}
