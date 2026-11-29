using Yarp.ReverseProxy.Configuration;

namespace TwinCourse.Gateway;

public static class GatewayRoutes
{
    public static readonly IReadOnlyList<RouteConfig> Routes =
    [
        Route("courses", "catalog", "/api/courses/{**rest}"),
        Route("wallet", "wallet", "/api/students/{studentId}/wallet/{**rest}"),
        Route("enrollments", "enrollment", "/api/enrollments/{**rest}"),
        Route("notifications", "notification", "/api/students/{studentId}/notifications")
    ];

    public static readonly IReadOnlyList<ClusterConfig> Clusters =
    [
        Cluster("catalog"),
        Cluster("wallet"),
        Cluster("enrollment"),
        Cluster("notification")
    ];

    private static RouteConfig Route(string id, string cluster, string path) =>
        new() { RouteId = id, ClusterId = cluster, Match = new RouteMatch { Path = path } };

    private static ClusterConfig Cluster(string service) =>
        new()
        {
            ClusterId = service,
            Destinations = new Dictionary<string, DestinationConfig>
            {
                [service] = new() { Address = $"http://{service}" }
            }
        };
}
