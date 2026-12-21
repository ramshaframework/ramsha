using Ramsha.Localization.Abstractions;

namespace Ramsha.Localization;

/// <summary>
/// Provides the supported and default languages available to the localization system.
/// </summary>
public interface ILocalizationLanguagesProvider
{
    /// <summary>
    /// Returns all supported languages.
    /// </summary>
    Task<IReadOnlyList<LanguageInfo>> GetSupportedLanguagesAsync();

    /// <summary>
    /// Returns the default language, or <see langword="null"/> if none is configured.
    /// </summary>
    Task<LanguageInfo?> GetDefaultLanguage();
}
