using System.Collections.Concurrent;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Creates and caches <see cref="RamshaStringLocalizer"/> instances for registered localization resources.
/// </summary>
/// <param name="options">Configured localization options.</param>
/// <param name="resourcesLoader">The loader passed to created localizers.</param>
public class RamshaStringLocalizerFactory(
    IOptions<RamshaLocalizationOptions> options,
    IRamshaResourcesLoader resourcesLoader) : IStringLocalizerFactory
{
    private readonly ConcurrentDictionary<string, IStringLocalizer> _localizerCache = new();

    /// <inheritdoc />
    public IStringLocalizer Create(Type resourceSource)
    {
        var name = ResourceNameAttribute.GetName(resourceSource);
        var cacheKey = $"{name}";

        return _localizerCache.GetOrAdd(cacheKey, _ =>
            new RamshaStringLocalizer(
                options.Value.Resources.Get(name),
                resourcesLoader));
    }

    /// <inheritdoc />
    public IStringLocalizer Create(string name, string location)
    {
        var cacheKey = $"{location}.{name}";
        return _localizerCache.GetOrAdd(cacheKey, _ =>
            new RamshaStringLocalizer(
                options.Value.Resources.Get(name),
                resourcesLoader));
    }
}
