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
}
