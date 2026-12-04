using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;

namespace Microsoft.Extensions.DependencyInjection;

public static class RamshaResultServiceCollectionExtensions
{
    public static IServiceCollection AddRamshaResultLocalization(this IServiceCollection services,
        Action<RamshaErrorLocalizationOptions>? configure = null)
    {
        services.AddLogging();
        services.AddLocalization();
        services.AddOptions<RamshaErrorLocalizationOptions>();
        services.TryAddTransient<IRamshaErrorLocalizer, RamshaErrorLocalizer>();
        if (configure is not null) services.Configure(configure);
        return services;
    }
}
