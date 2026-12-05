using System.Text.Json.Serialization;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>Application bootstrap sections. Localization is optional; future settings belong alongside it.</summary>
public class RamshaApplicationConfiguration
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RamshaClientLocalizationConfiguration? Localization { get; set; }

    public Dictionary<string, object?> ExtraProperties { get; } = new(StringComparer.Ordinal);
}

public record RamshaClientLocalizationConfiguration(
    string DefaultCulture,
    IReadOnlyList<RamshaLocalizationLanguage> Languages,
    RamshaLocalizationLanguage CurrentCulture,
    IReadOnlyDictionary<string, RamshaClientLocalizationResource> Resources);

public record RamshaClientLocalizationResource(IReadOnlyList<string> BaseResources)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Texts { get; init; }
}

public record RamshaLocalizationResourceBundle(
    string Culture,
    IReadOnlyDictionary<string, Dictionary<string, string>> Resources);
