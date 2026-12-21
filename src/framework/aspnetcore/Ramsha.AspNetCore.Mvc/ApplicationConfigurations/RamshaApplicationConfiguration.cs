using System.Text.Json.Serialization;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>
/// Application bootstrap sections. Localization is optional; future settings belong alongside it.
/// </summary>
public class RamshaApplicationConfiguration
{
    /// <summary>Gets or sets the localization configuration section, when enabled and permitted.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RamshaClientLocalizationConfiguration? Localization { get; set; }

    /// <summary>Gets additional module-contributed bootstrap entries.</summary>
    public Dictionary<string, object?> ExtraProperties { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// Localization metadata and optional resource texts included in the client bootstrap payload.
/// </summary>
public record RamshaClientLocalizationConfiguration(
    string DefaultCulture,
    IReadOnlyList<RamshaLocalizationLanguage> Languages,
    RamshaLocalizationLanguage CurrentCulture,
    IReadOnlyDictionary<string, RamshaClientLocalizationResource> Resources);

/// <summary>
/// Describes a single client-accessible localization resource and its visible base resources.
/// </summary>
public record RamshaClientLocalizationResource(IReadOnlyList<string> BaseResources)
{
    /// <summary>Gets the localized key/value pairs when requested inline.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Texts { get; init; }
}

/// <summary>
/// Bundle of merged localization resource dictionaries returned for a resolved culture.
/// </summary>
public record RamshaLocalizationResourceBundle(
    string Culture,
    IReadOnlyDictionary<string, Dictionary<string, string>> Resources);
