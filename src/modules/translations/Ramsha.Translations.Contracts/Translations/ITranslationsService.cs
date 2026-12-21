namespace Ramsha.Translations.Contracts;

/// <summary>
/// Application service contract for reading resources and persisting translation overrides.
/// </summary>
public interface ITranslationsService
{
    /// <summary>Creates or updates a dynamic translation override.</summary>
    Task<RamshaResult<TranslationDto?>> SetAsync(string key, string value, string resourceName, string culture);

    /// <summary>Returns a paged list of persisted translation overrides.</summary>
    Task<PagedResult<TranslationDto>> GetAll(PaginationParams paginationParams);

    /// <summary>Returns all registered localization resource definitions.</summary>
    Task<RamshaResult<IReadOnlyList<LocalizationResourceDto>>> GetAllResources();
}
