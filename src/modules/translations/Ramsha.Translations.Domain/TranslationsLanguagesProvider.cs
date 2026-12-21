using Ramsha.Localization;
using Ramsha.Localization.Abstractions;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Supplies active and default localization languages from the persisted language repository.
/// </summary>
public class TranslationsLanguagesProvider(ILanguageRepository languageRepository) : ILocalizationLanguagesProvider
{
    /// <inheritdoc />
    public async Task<LanguageInfo?> GetDefaultLanguage()
    {
        var language = await languageRepository.FindAsync(x => x.IsDefault && x.IsActive);
        return language is not null ? new LanguageInfo(language.Culture, language.DisplayName) : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LanguageInfo>> GetSupportedLanguagesAsync()
    {
        var languages = await languageRepository.GetListAsync(x => x.IsActive);

        return languages
            .Select(lang => new LanguageInfo(lang.Culture, lang.DisplayName))
            .ToList();
    }
}
