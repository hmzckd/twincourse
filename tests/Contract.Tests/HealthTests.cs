using System.Net;
using System.Net.Http.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class HealthTests(TwinCourseApp app)
{
    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var response = await app.Client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Root_endpoint_names_the_architecture()
    {
        var info = await app.Client.GetFromJsonAsync<ServiceInfoResponse>("/", TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.Equal(app.Architecture, info.Architecture);
    }
}
