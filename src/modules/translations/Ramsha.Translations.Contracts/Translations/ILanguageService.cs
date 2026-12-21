namespace Ramsha.Translations.Contracts;

/// <summary>
/// Application service contract for managing supported cultures.
/// </summary>
public interface ILanguagesService
{
    /// <summary>Returns a paged list of languages.</summary>
    Task<PagedResult<LanguageDto>> GetPaged(PaginationParams paginationParams);

    /// <summary>Finds a language by its culture code.</summary>
    Task<RamshaResult<LanguageDto?>> FindByCulture(string culture);

    /// <summary>Creates a new language entry.</summary>
    Task<RamshaResult<LanguageDto?>> Create(string culture, string? displayName = null);

    /// <summary>Deletes a non-default language entry by culture code.</summary>
    Task<IRamshaResult> DeleteByCulture(string culture);

    /// <summary>Deactivates a non-default language entry by culture code.</summary>
    Task<IRamshaResult> DeactivateByCulture(string culture);

    /// <summary>Activates a language entry by culture code.</summary>
    Task<IRamshaResult> ActivateByCulture(string culture);

    /// <summary>Sets an active language as the default culture.</summary>
    Task<IRamshaResult> SetDefaultByCulture(string culture);
}
