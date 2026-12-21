namespace Ramsha.Localization;

/// <summary>
/// A transport-independent snapshot of the current language provider.
/// </summary>
/// <param name="DefaultCulture">The default culture name, or <see langword="null"/> if none is selected.</param>
/// <param name="Languages">The list of supported languages and their text directions.</param>
public record RamshaLocalizationConfiguration(
    string? DefaultCulture,
    IReadOnlyList<RamshaLocalizationLanguage> Languages);

/// <summary>
/// Describes a supported language including its layout direction (<c>ltr</c> or <c>rtl</c>).
/// </summary>
/// <param name="Culture">The normalized BCP-47 culture name.</param>
/// <param name="DisplayName">The human-readable display name.</param>
/// <param name="Direction">The text direction (<c>ltr</c> or <c>rtl</c>).</param>
public record RamshaLocalizationLanguage(string Culture, string DisplayName, string Direction);

/// <summary>
/// Reads effective localization data without depending on a database or HTTP.
/// </summary>
public interface IRamshaLocalizationReader
{
    /// <summary>
    /// Returns the effective default and supported language configuration.
    /// </summary>
    Task<RamshaLocalizationConfiguration> GetConfigurationAsync();

    /// <summary>
    /// Returns raw, merged templates for a registered resource and supported culture,
    /// or <see langword="null"/> when either is unavailable. Does not change the ambient culture.
    /// HTTP callers must separately authorize access to the resource.
    /// </summary>
    /// <param name="resourceName">The logical localization resource name.</param>
    /// <param name="culture">The requested culture name.</param>
    Task<Dictionary<string, string>?> GetResourceAsync(string resourceName, string culture);

    /// <summary>
    /// Reads a batch without partial results. Default implementation preserves
    /// compatibility with existing readers implementing only single-resource reads.
    /// </summary>
    /// <param name="resourceNames">The logical localization resource names to read.</param>
    /// <param name="culture">The requested culture name.</param>
    /// <returns>A dictionary keyed by resource name, or <see langword="null"/> if any resource or culture is unavailable.</returns>
    async Task<Dictionary<string, Dictionary<string, string>>?> GetResourcesAsync(
        IReadOnlyCollection<string> resourceNames,
        string culture)
    {
        ArgumentNullException.ThrowIfNull(resourceNames);
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var name in resourceNames.Distinct(StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            var resource = await GetResourceAsync(name, culture);
            if (resource is null)
            {
                return null;
            }

            result[name] = resource;
        }

        return result;
    }
}
