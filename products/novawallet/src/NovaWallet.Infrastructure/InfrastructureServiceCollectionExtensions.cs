using Microsoft.Extensions.DependencyInjection;
using NovaWallet.Infrastructure.Http;

namespace NovaWallet.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddNovaWalletInfrastructure(this IServiceCollection services, Uri baseAddress)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<AuthHeaderPropagationHandler>();

        services.AddHttpClient<IPlatformLedgerClient, PlatformLedgerClient>(client =>
            {
                client.BaseAddress = baseAddress;
                client.Timeout = TimeSpan.FromSeconds(2); // section 7.2: 2 second per-attempt timeout for ledger calls
            })
            .AddHttpMessageHandler<AuthHeaderPropagationHandler>();

        return services;
    }
}
