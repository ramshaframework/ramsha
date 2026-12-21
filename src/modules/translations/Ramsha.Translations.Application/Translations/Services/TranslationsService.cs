using Ramsha.Common.Application;
using Ramsha.Localization;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Application;

/// <summary>
/// Application service managing supported languages.
/// </summary>
public class LanguagesService(
    LanguageManager languageManager,
    ILanguageRepository repository) : RamshaService, ILanguagesService
{
    /// <inheritdoc />
    public async Task<IRamshaResult> ActivateByCulture(string culture)
        => await languageManager.ActivateByCulture(culture);

    /// <inheritdoc />
    public async Task<RamshaResult<LanguageDto?>> Create(string culture, string? displayName = null)
    {
        var result = await languageManager.Create(culture, displayName);
        if (!result.Succeeded)
        {
            return result.Error;
        }

        return result.Value?.ToDto();
    }

    /// <inheritdoc />
    public async Task<IRamshaResult> DeactivateByCulture(string culture)
        => await languageManager.DeactivateByCulture(culture);

    /// <inheritdoc />
    public async Task<IRamshaResult> DeleteByCulture(string culture)
        => await languageManager.DeleteByCulture(culture);

    /// <inheritdoc />
    public async Task<RamshaResult<LanguageDto?>> FindByCulture(string culture)
    {
        var language = await repository.FindAsync(x => x.Culture == culture);
        if (language is null)
        {
            return NotFound();
        }

        return language.ToDto();
    }

    /// <inheritdoc />
    public async Task<PagedResult<LanguageDto>> GetPaged(PaginationParams paginationParams)
    {
        return await repository.GetPagedAsync(paginationParams, l => l.ToDto());
    }

    /// <inheritdoc />
    public async Task<IRamshaResult> SetDefaultByCulture(string culture)
        => await languageManager.SetDefaultByCulture(culture);
}

/// <summary>
/// Application service managing dynamic translation overrides and resource metadata.
/// </summary>
public class TranslationsService(
    TranslationsManager manager,
    ITranslationRepository repository,
    IResourcesDefinitionsProvider resourcesDefinitionsProvider) : RamshaService, ITranslationsService
{
    /// <inheritdoc />
    public async Task<PagedResult<TranslationDto>> GetAll(PaginationParams paginationParams)
    {
        return await repository.GetPagedAsync(paginationParams, t => t.ToDto());
    }

    /// <inheritdoc />
    public async Task<RamshaResult<IReadOnlyList<LocalizationResourceDto>>> GetAllResources()
    {
        var resources = await resourcesDefinitionsProvider.GetAllResourcesAsync();
        return resources.Select(x => x.ToDto()).ToList();
    }

    /// <inheritdoc />
    public async Task<RamshaResult<TranslationDto?>> SetAsync(string key, string value, string resourceName, string culture)
    {
        var domainResult = await manager.SetAsync(key, value, resourceName, culture);
        if (!domainResult.Succeeded)
        {
            return domainResult.Error!;
        }

        return domainResult.Value?.ToDto();
    }
}
