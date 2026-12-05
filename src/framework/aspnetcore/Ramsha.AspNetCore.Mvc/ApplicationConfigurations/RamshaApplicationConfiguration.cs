using System.Text.Json.Serialization;
using Ramsha.Localization;

namespace Ramsha.AspNetCore.Mvc;

/// <summary>Application bootstrap sections. Localization is optional; future settings belong alongside it.</summary>
public class RamshaApplicationConfiguration
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RamshaClientLocalizationConfiguration? Localization { get; init; }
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
