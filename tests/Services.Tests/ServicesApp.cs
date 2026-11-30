using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using RabbitMQ.Client;
using TwinCourse.Messaging;
using Wolverine;
using Wolverine.RabbitMQ;

[assembly: AssemblyFixture(typeof(TwinCourse.Services.Tests.ServicesApp))]

namespace TwinCourse.Services.Tests;

public sealed class ServicesApp : IAsyncLifetime
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);

    private DistributedApplication? _app;
    private IHost? _testBus;
    private string _rabbitMq = "";

    public HttpClient Gateway { get; private set; } = null!;

    public IMessageBus Bus => _testBus!.Services.GetRequiredService<IMessageBus>();

    public async ValueTask InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(StartTimeout);
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.TwinCourse_AppHost_Services>(timeout.Token);
        TurnOffTelemetryExport(builder);

        _app = await builder.BuildAsync(timeout.Token);
        await _app.StartAsync(timeout.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("gateway", timeout.Token);

        Gateway = _app.CreateHttpClient("gateway");

        _rabbitMq = (await _app.GetConnectionStringAsync("rabbitmq", timeout.Token))!;
        _testBus = await Host.CreateDefaultBuilder()
            .UseWolverine(options =>
            {
                options.ServiceName = "services-tests";
                options.Discovery.DisableConventionalDiscovery();
                options.UseRabbitMq(new Uri(_rabbitMq));
                options.PublishMessage<DebitCredits>().ToRabbitQueue(MessagingSetup.WalletQueue);
            })
            .StartAsync(timeout.Token);
    }

    private static void TurnOffTelemetryExport(IDistributedApplicationTestingBuilder builder)
    {
        foreach (var project in builder.Resources.OfType<ProjectResource>())
        {
            builder.CreateResourceBuilder(project)
                .WithEnvironment(context => context.EnvironmentVariables.Remove("OTEL_EXPORTER_OTLP_ENDPOINT"));
        }
    }

    public async Task<NpgsqlConnection> OpenDatabaseAsync(string service)
    {
        var connection = new NpgsqlConnection(await _app!.GetConnectionStringAsync($"{service}-db"));
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        return connection;
    }

    public async Task StopAsync(string resource)
    {
        var ct = TestContext.Current.CancellationToken;
        var result = await _app!.ResourceCommands.ExecuteCommandAsync(resource, KnownResourceCommands.StopCommand, ct);
        Assert.True(result.Success, result.Message);
        await _app.ResourceNotifications.WaitForResourceAsync(resource, KnownResourceStates.TerminalStates, ct);
    }

    public async Task StartAsync(string resource)
    {
        var ct = TestContext.Current.CancellationToken;
        var result = await _app!.ResourceCommands.ExecuteCommandAsync(resource, KnownResourceCommands.StartCommand, ct);
        Assert.True(result.Success, result.Message);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync(resource, ct);
    }

    public async Task<TContext> CreateDbContextAsync<TContext>(string service) where TContext : DbContext
    {
        var options = new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(await _app!.GetConnectionStringAsync($"{service}-db"))
            .UseSnakeCaseNamingConvention()
            .Options;

        return (TContext)Activator.CreateInstance(typeof(TContext), options)!;
    }

    public async Task<BasicGetResult?> TakeDeadLetterAsync(Func<BasicGetResult, bool> match)
    {
        var ct = TestContext.Current.CancellationToken;
        var factory = new ConnectionFactory { Uri = new Uri(_rabbitMq) };
        await using var connection = await factory.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            var message = await channel.BasicGetAsync("wolverine-dead-letter-queue", autoAck: false, ct);
            if (message is null)
            {
                await Task.Delay(100, ct);
                continue;
            }

            if (match(message))
            {
                await channel.BasicAckAsync(message.DeliveryTag, multiple: false, ct);
                return message;
            }

            await channel.BasicNackAsync(message.DeliveryTag, multiple: false, requeue: true, ct);
        }

        return null;
    }

    public async ValueTask DisposeAsync()
    {
        Gateway?.Dispose();
        if (_testBus is not null)
        {
            await _testBus.StopAsync();
            _testBus.Dispose();
        }

        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }
}
