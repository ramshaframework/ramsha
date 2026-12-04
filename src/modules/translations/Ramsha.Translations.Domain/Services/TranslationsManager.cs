using Ramsha.Common.Domain;
using Ramsha.Localization;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Translations.Domain;

public class TranslationsManager(
    ITranslationRepository repository,
    ILanguageRepository languageRepository,
    IResourcesDefinitionsProvider resourcesDefinitionsProvider) : RamshaDomainManager
{
    public async Task<RamshaResult<Translation>> SetAsync(string key, string value, string resourceName, string culture)
    {
        if (string.IsNullOrWhiteSpace(key) || value is null || !TranslationCulture.TryNormalize(culture, out var name))
            return Invalid(message: "A key, value and valid culture are required.");
        var resources = await resourcesDefinitionsProvider.GetAllResourcesAsync();
        if (!resources.Any(x => x.Name == resourceName)) return Invalid(message: "Invalid resourceName.");

        using var uow = UnitOfWorkManager.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true);
        try
        {
            var language = await languageRepository.FindAsync(x => x.Culture == name);
            if (language is null) return Invalid(message: "Invalid culture.");
            var text = await repository.FindAsync(x => x.ResourceName == resourceName && x.Culture == name && x.Key == key);
            if (text is null)
            {
                text = new Translation(key, resourceName, name);
                // Initialize the required value before a repository can save the entity.
                text.SetValue(value);
                await repository.AddAsync(text);
            }
            else text.SetValue(value);
            await uow.CompleteAsync();
            return text;
        }
        catch
        {
            // OnCompleted failure occurs after commit; it cannot undo that commit.
            if (!uow.IsCompleted) await uow.RollbackAsync();
            throw;
        }
    }
}
