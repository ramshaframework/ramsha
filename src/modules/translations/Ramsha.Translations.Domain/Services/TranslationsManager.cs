using Microsoft.Extensions.DependencyInjection;
using Ramsha.Caching;
using Ramsha.Common.Domain;
using Ramsha.Localization;
using Ramsha.Translations.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Domain manager handling transactional creation, updates, and removal of translation overrides.
/// </summary>
public class TranslationsManager(
    ITranslationRepository repository,
    ILanguageRepository languageRepository,
    IResourcesDefinitionsProvider resourcesDefinitionsProvider) : RamshaDomainManager
{
    /// <summary>
    /// Remove only this resource/culture override so normal contributors provide the default again.
    /// </summary>
    public async Task<IRamshaResult> RestoreAsync(string resourceName, string culture, string key)
    {
        if (string.IsNullOrWhiteSpace(key) || !TranslationCulture.TryNormalize(culture, out var name))
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.AKeyAndValidCultureAreRequired);
        }

        if (!(await resourcesDefinitionsProvider.GetAllResourcesAsync()).Any(r => r.Name == resourceName))
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidResourceName);
        }

        var cache = ServiceProvider.GetRequiredService<IRamshaCache>();
        using var uow = UnitOfWorkManager.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true);
        try
        {
            var text = await repository.FindAsync(t => t.ResourceName == resourceName && t.Culture == name && t.Key == key);
            if (text is not null)
            {
                await repository.DeleteAsync(text);
            }

            uow.OnCompleted(async () => await cache.RemoveByTagAsync(RamshaResourcesLoader.ResourceTagPrefix + resourceName));
            await uow.CompleteAsync();
            return Success();
        }
        catch
        {
            if (!uow.IsCompleted)
            {
                await uow.RollbackAsync();
            }

            throw;
        }
    }

    /// <summary>Creates or updates a persisted override for the specified resource, culture, and key.</summary>
    public async Task<RamshaResult<Translation>> SetAsync(string key, string value, string resourceName, string culture)
    {
        if (string.IsNullOrWhiteSpace(key) || value is null || !TranslationCulture.TryNormalize(culture, out var name))
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.AKeyValueAndValidCultureAreRequired);
        }

        var resources = await resourcesDefinitionsProvider.GetAllResourcesAsync();
        if (!resources.Any(x => x.Name == resourceName))
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidResourceName);
        }

        using var uow = UnitOfWorkManager.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true);
        try
        {
            var language = await languageRepository.FindAsync(x => x.Culture == name);
            if (language is null)
            {
                return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture);
            }

            var text = await repository.FindAsync(x => x.ResourceName == resourceName && x.Culture == name && x.Key == key);
            if (text is null)
            {
                text = new Translation(key, resourceName, name);
                // Initialize the required value before a repository can save the entity.
                text.SetValue(value);
                await repository.AddAsync(text);
            }
            else
            {
                text.SetValue(value);
            }

            await uow.CompleteAsync();
            return text;
        }
        catch
        {
            // OnCompleted failure occurs after commit; it cannot undo that commit.
            if (!uow.IsCompleted)
            {
                await uow.RollbackAsync();
            }

            throw;
        }
    }
}
