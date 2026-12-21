using Ramsha;
using Ramsha.Account.Application;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for account application services.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>Registers the configured <c>IRamshaAccountService</c> implementation.</summary>
    public static IServiceCollection AddAccountApplicationServices(this IServiceCollection services)
    {
        var typesOptions = services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        var serviceTypes = typesOptions.GetAccountServiceOrBase();
        services.AddRamshaService(serviceTypes.ImplementationType, serviceTypes.InterfaceType);

        return services;
    }
}
