using System.Globalization;
using Microsoft.Extensions.Localization;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// <see cref="IRamshaStringLocalizer"/> implementation backed by <see cref="IRamshaResourcesLoader"/>.
/// </summary>
public class RamshaStringLocalizer : IRamshaStringLocalizer
{
    private readonly IRamshaResourcesLoader _resourcesLoader;
    private readonly ResourceDefinition _resource;

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaStringLocalizer"/> for a specific resource.
    /// </summary>
    /// <param name="resource">The localization resource definition.</param>
    /// <param name="resourcesLoader">The loader used to retrieve merged resource strings.</param>
    public RamshaStringLocalizer(
        ResourceDefinition resource,
        IRamshaResourcesLoader resourcesLoader)
    {
        _resource = resource;
        _resourcesLoader = resourcesLoader;
    }

    /// <inheritdoc />
    public LocalizedString this[string name]
    {
        get
        {
            var value = GetStringAsync(name).GetAwaiter().GetResult();
            return new LocalizedString(name, value ?? name, value is null);
        }
    }

    /// <inheritdoc />
    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            var text = this[name];
            return new(name, string.Format(CultureInfo.CurrentCulture, text.Value, arguments), text.ResourceNotFound);
        }
    }

    /// <inheritdoc />
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        var data = _resourcesLoader
            .LoadAsync(_resource, CultureInfo.CurrentUICulture, includeParentCultures)
            .GetAwaiter()
            .GetResult();
        return data.Select(x => new LocalizedString(x.Key, x.Value, false));
    }

    private async Task<string?> GetStringAsync(string key)
    {
        var resources = await _resourcesLoader
            .LoadAsync(_resource, CultureInfo.CurrentUICulture, true)
            .ConfigureAwait(false);
        return resources.TryGetValue(key, out var value) ? value : null;
    }
}

/// <summary>
/// Typed <see cref="IStringLocalizer{T}"/> wrapper delegating to <see cref="IStringLocalizerFactory"/>.
/// </summary>
/// <typeparam name="T">The localization resource marker type.</typeparam>
public class RamshaStringLocalizer<T> : IStringLocalizer<T>
{
    private readonly IStringLocalizer _localizer;

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaStringLocalizer{T}"/>.
    /// </summary>
    /// <param name="factory">The string localizer factory.</param>
    public RamshaStringLocalizer(IStringLocalizerFactory factory)
    {
        _localizer = factory.Create(typeof(T));
    }

    /// <inheritdoc />
    public LocalizedString this[string name] => _localizer[name];

    /// <inheritdoc />
    public LocalizedString this[string name, params object[] arguments] => _localizer[name, arguments];

    /// <inheritdoc />
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
        => _localizer.GetAllStrings(includeParentCultures);
}
