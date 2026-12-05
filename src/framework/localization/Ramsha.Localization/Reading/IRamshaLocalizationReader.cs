namespace Ramsha.Localization;

/// <summary>A transport-independent snapshot of the current language provider.</summary>
public record RamshaLocalizationConfiguration(
    string? DefaultCulture,
    IReadOnlyList<RamshaLocalizationLanguage> Languages);

public record RamshaLocalizationLanguage(string Culture, string DisplayName, string Direction);

/// <summary>Reads effective localization data without depending on a database or HTTP.</summary>
public interface IRamshaLocalizationReader
{
    Task<RamshaLocalizationConfiguration> GetConfigurationAsync();

    /// <summary>
    /// Returns raw, merged templates for a registered resource and supported culture,
    /// or null when either is unavailable. Does not change the ambient culture.
    /// HTTP callers must separately authorize access to the resource.
    /// </summary>
    Task<Dictionary<string, string>?> GetResourceAsync(string resourceName, string culture);

    /// <summary>
    /// Reads a batch without partial results. Default implementation preserves
    /// compatibility with existing readers implementing only single-resource reads.
    /// </summary>
    async Task<Dictionary<string, Dictionary<string, string>>?> GetResourcesAsync(
        IReadOnlyCollection<string> resourceNames, string culture)
    {
        ArgumentNullException.ThrowIfNull(resourceNames);
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var name in resourceNames.Distinct(StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var resource = await GetResourceAsync(name, culture);
            if (resource is null) return null;
            result[name] = resource;
        }
        return result;
    }
}
