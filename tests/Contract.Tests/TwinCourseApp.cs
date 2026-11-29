using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(TwinCourse.Contract.Tests.TwinCourseApp))]

namespace TwinCourse.Contract.Tests;

public sealed class TwinCourseApp : IAsyncLifetime
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);

    private DistributedApplication? _app;

    public string Architecture { get; } = Environment.GetEnvironmentVariable("TWINCOURSE_TARGET") ?? "monolith";

    public HttpClient Client { get; private set; } = null!;

    public void Requires(Feature feature)
    {
        if (Architecture == "services" && !Features.BuiltInServices.Contains(feature))
        {
            Assert.Skip($"{feature} is not built in the microservice version yet.");
        }
    }

    public async ValueTask InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(StartTimeout);
        var (builder, entryResource) = Architecture switch
        {
            "monolith" => (await DistributedApplicationTestingBuilder.CreateAsync<Projects.TwinCourse_AppHost_Monolith>(timeout.Token), "monolith"),
            "services" => (await DistributedApplicationTestingBuilder.CreateAsync<Projects.TwinCourse_AppHost_Services>(timeout.Token), "gateway"),
            _ => throw new InvalidOperationException($"Unknown TWINCOURSE_TARGET '{Architecture}'. Use 'monolith' or 'services'.")
        };

        _app = await builder.BuildAsync(timeout.Token);
        await _app.StartAsync(timeout.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync(entryResource, timeout.Token);

        Client = _app.CreateHttpClient(entryResource);
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}
