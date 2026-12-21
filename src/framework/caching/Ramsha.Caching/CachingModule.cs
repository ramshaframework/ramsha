using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Caching;

/// <summary>
/// Ramsha module that registers <see cref="HybridCache"/> and <see cref="IRamshaCache"/> services.
/// </summary>
public class CachingModule : RamshaModule
{
    /// <summary>
    /// Configures <see cref="HybridCache"/> from <see cref="RamshaCachingOptions"/> and registers <see cref="IRamshaCache"/>.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        var ramshaOptions = context.Services.ExecutePreparedOptions<RamshaCachingOptions>();

        context.Services.AddHybridCache(options =>
        {
            options.MaximumKeyLength = ramshaOptions.MaximumKeyLength;
            options.MaximumPayloadBytes = ramshaOptions.MaximumPayloadBytes;
            options.DefaultEntryOptions = new HybridCacheEntryOptions
            {
                Expiration = ramshaOptions.DefaultEntryOptions.Expiration,
                LocalCacheExpiration = ramshaOptions.DefaultEntryOptions.LocalCacheExpiration
            };
        });

        context.Services.AddSingleton<IRamshaCache, RamshaCache>();
    }
}
