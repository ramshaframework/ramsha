using Ramsha.Localization;

namespace Ramsha.Translations.Domain;

/// <summary>
/// Dynamic localization resource store loading persisted <see cref="Translation"/> overrides.
/// </summary>
public class TranslationsResourcesStore(ITranslationRepository repository)
    : LocalizationResourceStore("T")
{
    /// <inheritdoc />
    public override bool IsDynamic => true;

    /// <inheritdoc />
    public override async Task FillAsync(
        Dictionary<string, string> result,
        ResourceDefinition rootResource,
        IReadOnlyList<ResourceDefinition> resourceHierarchy,
        string culture,
        CancellationToken cancellationToken = default)
    {
        var resourceNames = resourceHierarchy
            .Select(r => r.Name)
            .ToList();

        var texts = await repository
            .GetListAsync(
                x => resourceNames.Contains(x.ResourceName) && x.Culture == culture,
                cancellationToken: cancellationToken);

        var byResource = texts.ToLookup(text => text.ResourceName, StringComparer.Ordinal);
        foreach (var resource in resourceHierarchy)
        {
            foreach (var text in byResource[resource.Name])
            {
                result[text.Key] = text.Value;
            }
        }
    }
}
