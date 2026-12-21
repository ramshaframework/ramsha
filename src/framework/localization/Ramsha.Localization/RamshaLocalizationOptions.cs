using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Configuration options for Ramsha localization resources, caching, and languages.
/// </summary>
public class RamshaLocalizationOptions
{
    /// <summary>
    /// Gets or sets the distributed cache expiration for loaded localization resources.
    /// </summary>
    public TimeSpan ResourcesCacheExpiration { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// Gets or sets the local in-memory cache expiration for loaded localization resources.
    /// </summary>
    public TimeSpan ResourcesLocalCacheExpiration { get; set; } = TimeSpan.FromDays(1);

    /// <summary>
    /// Gets or sets the registered localization resource definitions.
    /// </summary>
    public ResourceDefinitions Resources { get; set; } = [];

    /// <summary>
    /// Gets or sets the default base path on disk containing JSON localization resource folders.
    /// </summary>
    public string ResourcesPath { get; set; } = "Resources";

    /// <summary>
    /// Gets or sets the default language used when no specific culture is active.
    /// </summary>
    public LanguageInfo DefaultLanguage { get; set; } = new("ar", "ar");

    /// <summary>
    /// Gets or sets the fallback list of supported languages.
    /// </summary>
    public LanguageInfo[] SupportedLanguages { get; set; } = [new("ar", "ar"), new("en", "en")];

    /// <summary>
    /// Gets the ordered list of <see cref="ILocalizationResourceStore"/> types contributing localized strings.
    /// </summary>
    public ITypeList<ILocalizationResourceStore> ResourcesStores { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaLocalizationOptions"/>.
    /// </summary>
    public RamshaLocalizationOptions()
    {
        ResourcesStores = new TypeList<ILocalizationResourceStore>();
    }
}
