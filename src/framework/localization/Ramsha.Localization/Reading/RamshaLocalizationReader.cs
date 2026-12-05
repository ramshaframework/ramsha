using System.Globalization;
using Microsoft.Extensions.Options;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

public class RamshaLocalizationReader(
    ILocalizationLanguagesProvider languages,
    IRamshaResourcesLoader loader,
    IOptions<RamshaLocalizationOptions> options) : IRamshaLocalizationReader
{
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
            if (culture is null || !seen.Add(culture.Name)) continue;
            result.Add(new(culture.Name, item.DisplayName, culture.TextInfo.IsRightToLeft ? "rtl" : "ltr"));
        }
        var preferredName = ParseCulture(preferred?.Culture ?? configuration.DefaultLanguage.Culture)?.Name;
        var selected = result.FirstOrDefault(item => string.Equals(item.Culture, preferredName, StringComparison.OrdinalIgnoreCase))
            ?? result.FirstOrDefault();
        return new(selected?.Culture, result);
    }

    public async Task<Dictionary<string, string>?> GetResourceAsync(string resourceName, string culture)
    {
        if (string.IsNullOrWhiteSpace(resourceName) ||
            !options.Value.Resources.TryGetValue(resourceName, out var resource)) return null;
        var selected = ParseCulture(culture);
        if (selected is null) return null;
        var configuration = await GetConfigurationAsync();
        if (!configuration.Languages.Any(item => string.Equals(item.Culture, selected.Name, StringComparison.OrdinalIgnoreCase)))
            return null;
        // Preserve i18next placeholders, dotted keys and plural/context suffixes.
        return await loader.LoadAsync(resource, selected, includeParents: true);
    }

    private static CultureInfo? ParseCulture(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        try
        {
            var culture = CultureInfo.GetCultureInfo(name);
            return culture.Name.Length == 0 ? null : culture;
        }
        catch (CultureNotFoundException) { return null; }
    }
}
