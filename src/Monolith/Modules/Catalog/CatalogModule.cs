using TwinCourse.Monolith.Modules.Catalog.Internal;

namespace TwinCourse.Monolith.Modules.Catalog;

public static class CatalogModule
{
    public static IEndpointRouteBuilder MapCatalogModule(this IEndpointRouteBuilder app)
    {
        CatalogEndpoints.Map(app);
        return app;
    }
}
