using TwinCourse.Monolith.Modules.Wallet.Internal;

namespace TwinCourse.Monolith.Modules.Wallet;

public static class WalletModule
{
    public static IServiceCollection AddWalletModule(this IServiceCollection services) =>
        services.AddScoped<IWalletModule, WalletService>();

    public static IEndpointRouteBuilder MapWalletModule(this IEndpointRouteBuilder app)
    {
        WalletEndpoints.Map(app);
        return app;
    }
}
