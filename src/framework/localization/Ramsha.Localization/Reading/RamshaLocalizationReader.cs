using System.Globalization;
using Microsoft.Extensions.Options;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Default <see cref="IRamshaLocalizationReader"/> implementation backed by
/// <see cref="ILocalizationLanguagesProvider"/> and <see cref="IRamshaResourcesLoader"/>.
/// </summary>
/// <param name="languages">Provider supplying supported and default languages.</param>
/// <param name="loader">Resource loader returning merged localization entries.</param>
/// <param name="options">Configured localization options.</param>
public class RamshaLocalizationReader(
    ILocalizationLanguagesProvider languages,
    IRamshaResourcesLoader loader,
    IOptions<RamshaLocalizationOptions> options) : IRamshaLocalizationReader
{
    /// <inheritdoc />
    public async Task<RamshaLocalizationConfiguration> GetConfigurationAsync()
    {
        var supported = await languages.GetSupportedLanguagesAsync();
        var preferred = await languages.GetDefaultLanguage();
        var configuration = options.Value;

        // Match request localization's empty-provider fallback. Never re-enable
        // configured languages when a provider already supplies supported ones.
        IEnumerable<LanguageInfo> source = supported.Count == 0
            ? configuration.SupportedLanguages.Append(configuration.DefaultLanguage)
            : supported;

        var result = new List<RamshaLocalizationLanguage>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in source)
        {
            var culture = ParseCulture(item.Culture);
            if (culture is null || !seen.Add(culture.Name))
            {
                continue;
            }

            result.Add(new(culture.Name, item.DisplayName, culture.TextInfo.IsRightToLeft ? "rtl" : "ltr"));
        }

        var preferredName = ParseCulture(preferred?.Culture ?? configuration.DefaultLanguage.Culture)?.Name;
        var selected = result.FirstOrDefault(item => string.Equals(item.Culture, preferredName, StringComparison.OrdinalIgnoreCase))
            ?? result.FirstOrDefault();

        return new(selected?.Culture, result);
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, string>?> GetResourceAsync(string resourceName, string culture)
    {
        var result = await GetResourcesAsync([resourceName], culture);
        return result is null ? null : result[resourceName];
    }

    /// <inheritdoc />
    public async Task<Dictionary<string, Dictionary<string, string>>?> GetResourcesAsync(
        IReadOnlyCollection<string> resourceNames,
        string culture)
    {
        ArgumentNullException.ThrowIfNull(resourceNames);
        var definitions = new Dictionary<string, ResourceDefinition>(StringComparer.Ordinal);
        foreach (var name in resourceNames)
        {
            if (string.IsNullOrWhiteSpace(name) || !options.Value.Resources.TryGetValue(name, out var resource))
            {
                return null;
            }

            definitions[name] = resource;
        }

        var selected = ParseCulture(culture);
        if (selected is null)
        {
            return null;
        }

        // One provider snapshot per batch, not one query pair per resource.
        var configuration = await GetConfigurationAsync();
        if (!configuration.Languages.Any(item => string.Equals(item.Culture, selected.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var (name, resource) in definitions)
        {
            // Serial reads also support providers/stores sharing a scoped DbContext.
            // Preserve i18next placeholders, dotted keys and plural/context suffixes.
            result[name] = await loader.LoadAsync(resource, selected, includeParents: true);
        }

        return result;
    }

    private static CultureInfo? ParseCulture(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        try
        {
            var culture = CultureInfo.GetCultureInfo(name);
            return culture.Name.Length == 0 ? null : culture;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
