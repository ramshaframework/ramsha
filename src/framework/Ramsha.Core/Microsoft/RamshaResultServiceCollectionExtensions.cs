using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// DI registration helpers for localized error result formatting.
/// </summary>
public static class RamshaResultServiceCollectionExtensions
{
    /// <summary>Registers logging, localization, options, and <see cref="IRamshaErrorLocalizer"/>.</summary>
    public static IServiceCollection AddRamshaResultLocalization(
        this IServiceCollection services,
        Action<RamshaErrorLocalizationOptions>? configure = null)
    {
        services.AddLogging();
        services.AddLocalization();
        services.AddOptions<RamshaErrorLocalizationOptions>();
        services.TryAddTransient<IRamshaErrorLocalizer, RamshaErrorLocalizer>();
        if (configure is not null)
        {
            services.Configure(configure);
        }

        return services;
    }
}
