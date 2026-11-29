using TwinCourse.Monolith.Modules.Wallet.Internal;

namespace TwinCourse.Monolith.Modules.Wallet;

public static class WalletModule
{
    public static IEndpointRouteBuilder MapWalletModule(this IEndpointRouteBuilder app)
    {
        WalletEndpoints.Map(app);
        return app;
    }
}
