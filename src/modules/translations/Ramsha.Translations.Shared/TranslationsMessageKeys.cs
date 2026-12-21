namespace Ramsha.Translations.Shared;

/// <summary>
/// Localization keys for validation and domain errors emitted by the translations module.
/// </summary>
public static class TranslationsMessageKeys
{
    /// <summary>Error key indicating both a key and a valid culture are required.</summary>
    public const string AKeyAndValidCultureAreRequired = "Translations:Messages:AKeyAndValidCultureAreRequired";

    /// <summary>Error key indicating key, value, and a valid culture are required.</summary>
    public const string AKeyValueAndValidCultureAreRequired = "Translations:Messages:AKeyValueAndValidCultureAreRequired";

    /// <summary>Error key indicating a language must be activated before becoming default.</summary>
    public const string ActivateTheLanguageFirstToSetItAsDefault = "Translations:Messages:ActivateTheLanguageFirstToSetItAsDefault";

    /// <summary>Error key indicating the provided culture code is invalid.</summary>
    public const string InvalidCulture = "Translations:Messages:InvalidCulture";

    /// <summary>Error key indicating pagination parameters are invalid.</summary>
    public const string InvalidPagination = "Translations:Messages:InvalidPagination";

    /// <summary>Error key indicating the resource name is invalid.</summary>
    public const string InvalidResourceName = "Translations:Messages:InvalidResourceName";

    /// <summary>Error key indicating no language exists for the culture.</summary>
    public const string NoLanguageFoundForThisCulture = "Translations:Messages:NoLanguageFoundForThisCulture";

    /// <summary>Error key indicating no language was found with the given culture.</summary>
    public const string NoLanguageFoundWithThisCulture = "Translations:Messages:NoLanguageFoundWithThisCulture";

    /// <summary>Error key indicating invalid page number or page size range.</summary>
    public const string PageNumberMustBePositiveAndPageSizeMustBeBetween1 = "Translations:Messages:PageNumberMustBePositiveAndPageSizeMustBeBetween1";

    /// <summary>Error key indicating another default language must be chosen before deactivation.</summary>
    public const string SelectAnotherDefaultLanguageBeforeDeactivatingThisLanguage = "Translations:Messages:SelectAnotherDefaultLanguageBeforeDeactivatingThisLanguage";

    /// <summary>Error key indicating another default language must be chosen before deletion.</summary>
    public const string SelectAnotherDefaultLanguageBeforeDeletingThisLanguage = "Translations:Messages:SelectAnotherDefaultLanguageBeforeDeletingThisLanguage";

    /// <summary>Error key indicating a language with the culture already exists.</summary>
    public const string ThereIsAlreadyALanguageWithThisCulture = "Translations:Messages:ThereIsAlreadyALanguageWithThisCulture";

    /// <summary>Error key indicating the referenced language is unknown.</summary>
    public const string UnknownLanguage = "Translations:Messages:UnknownLanguage";

    /// <summary>Error key indicating the referenced localization resource is unknown.</summary>
    public const string UnknownLocalizationResource = "Translations:Messages:UnknownLocalizationResource";

    /// <summary>Error key indicating the default language cannot be deactivated.</summary>
    public const string CannotDeactivateTheDefaultLanguage = "Translations:Messages:CannotDeactivateTheDefaultLanguage";

    /// <summary>Error key indicating the default language must remain active.</summary>
    public const string DefaultLanguageMustBeActive = "Translations:Messages:DefaultLanguageMustBeActive";
}
