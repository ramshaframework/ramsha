using Ramsha.Localization;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Application;

/// <summary>
/// Mapping extensions converting translation domain models into DTOs.
/// </summary>
public static class MappingsExtensions
{
    /// <summary>Maps a <see cref="Language"/> entity to <see cref="LanguageDto"/>.</summary>
    public static LanguageDto ToDto(this Language language)
    {
        return new LanguageDto(language.Id, language.Culture, language.DisplayName, language.IsActive, language.IsDefault);
    }

    /// <summary>Maps a <see cref="Translation"/> entity to <see cref="TranslationDto"/>.</summary>
    public static TranslationDto ToDto(this Translation translation)
    {
        return new TranslationDto(translation.Key, translation.Value, translation.ResourceName, translation.Culture);
    }

    /// <summary>Maps a <see cref="ResourceDefinition"/> to <see cref="LocalizationResourceDto"/>.</summary>
    public static LocalizationResourceDto ToDto(this ResourceDefinition resourceDefinition)
    {
        return new LocalizationResourceDto(resourceDefinition.Name, resourceDefinition.Stores.ToList());
    }
}
