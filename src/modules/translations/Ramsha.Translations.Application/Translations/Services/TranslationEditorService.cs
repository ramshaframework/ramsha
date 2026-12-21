using System.Globalization;
using Microsoft.Extensions.Options;
using Ramsha.Common.Application;
using Ramsha.Localization;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;
using Ramsha.Translations.Shared;

namespace Ramsha.Translations.Application;

/// <summary>
/// Application service backing the translation editor comparison, lookup, and override restore endpoints.
/// </summary>
public class TranslationEditorService(
    IOptions<RamshaLocalizationOptions> options,
    IRamshaResourcesLoader loader,
    JsonLocalizationResourcesStore jsonStore,
    ILanguageRepository languages,
    ITranslationRepository translations,
    TranslationsManager manager) : RamshaService, ITranslationEditorService
{
    /// <inheritdoc />
    public Task<IRamshaResult> RestoreAsync(string resourceName, string culture, string key)
        => manager.RestoreAsync(resourceName, culture, key);

    /// <inheritdoc />
    public async Task<IRamshaResult> GetListAsync(TranslationTextQuery input)
    {
        if (string.IsNullOrWhiteSpace(input.ResourceName) || !options.Value.Resources.TryGetValue(input.ResourceName, out var resource))
        {
            return NotFound().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.UnknownLocalizationResource);
        }

        if (input.Pagination.PageNumber < 1 || input.Pagination.PageSize is < 1 or > 200)
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidPagination);
        }

        CultureInfo baseCulture, targetCulture;
        try
        {
            baseCulture = CultureInfo.GetCultureInfo(input.BaseCulture ?? string.Empty);
            targetCulture = CultureInfo.GetCultureInfo(input.Culture ?? string.Empty);
        }
        catch (CultureNotFoundException)
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture);
        }

        if (baseCulture.Name.Length == 0 || targetCulture.Name.Length == 0)
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture);
        }

        var baseName = baseCulture.Name;
        var targetName = targetCulture.Name;
        if (await languages.FindAsync(l => l.Culture == baseName) is null ||
            await languages.FindAsync(l => l.Culture == targetName) is null)
        {
            return NotFound().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.UnknownLanguage);
        }

        var baseline = await loader.LoadAsync(resource, baseCulture, includeParents: true);
        // Do not mark inherited/parent-culture text as a translated target entry.
        var target = await loader.LoadAsync(
            resource,
            targetCulture,
            new LocalizationResourceReadOptions(IncludeParents: false, IncludeBases: false));
        var overrides = await translations.GetListAsync(t => t.ResourceName == input.ResourceName && t.Culture == targetName);
        var localKeys = overrides.Select(t => t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var entries = baseline.Keys.Concat(target.Keys).Distinct(StringComparer.OrdinalIgnoreCase).Select(key =>
        {
            baseline.TryGetValue(key, out var baseValue);
            target.TryGetValue(key, out var value);
            return new TranslationTextDto(key, baseValue, value, localKeys.Contains(key));
        }).Where(entry => !input.OnlyEmpty || string.IsNullOrEmpty(entry.Value))
          .Where(entry => string.IsNullOrEmpty(input.Search) ||
              entry.Key.Contains(input.Search, StringComparison.OrdinalIgnoreCase) ||
              (entry.BaseValue?.Contains(input.Search, StringComparison.OrdinalIgnoreCase) ?? false) ||
              (entry.Value?.Contains(input.Search, StringComparison.OrdinalIgnoreCase) ?? false))
          .OrderBy(entry => entry.Key, StringComparer.Ordinal).ToArray();

        var skip = ((long)input.Pagination.PageNumber - 1) * input.Pagination.PageSize;
        return new PagedResult<TranslationTextDto>(
            entries.Skip((int)Math.Min(skip, entries.Length)).Take(input.Pagination.PageSize).ToList(),
            new(entries.Length, input.Pagination.PageSize, input.Pagination.PageNumber));
    }

    /// <inheritdoc />
    public async Task<IRamshaResult> GetAsync(string resourceName, string culture, PaginationParams pagination, string? search = null)
    {
        if (string.IsNullOrWhiteSpace(resourceName) || !options.Value.Resources.TryGetValue(resourceName, out var resource))
        {
            return NotFound().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.UnknownLocalizationResource);
        }

        if (pagination.PageNumber < 1 || pagination.PageSize is < 1 or > 200)
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.PageNumberMustBePositiveAndPageSizeMustBeBetween1);
        }

        CultureInfo selected;
        try
        {
            selected = CultureInfo.GetCultureInfo(culture ?? string.Empty);
        }
        catch (CultureNotFoundException)
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture);
        }

        if (selected.Name.Length == 0)
        {
            return Invalid().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.InvalidCulture);
        }

        var name = selected.Name;
        // Administrators can prepare inactive languages, unlike UI resource reads.
        if (await languages.FindAsync(l => l.Culture == name) is null)
        {
            return NotFound().WithLocalizedMessage<RamshaTranslationsResource>(TranslationsMessageKeys.UnknownLanguage);
        }

        var hierarchy = options.Value.Resources.GetHierarchy(resource);
        var baseline = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var cultures = new Stack<CultureInfo>();
        for (var current = selected; current != CultureInfo.InvariantCulture; current = current.Parent)
        {
            cultures.Push(current);
        }

        var jsonResources = hierarchy.Where(r => r.Stores.Count == 0 || r.Stores.Contains(jsonStore.GetName())).ToArray();
        foreach (var item in cultures)
        {
            if (jsonResources.Length > 0)
            {
                await jsonStore.FillAsync(baseline, resource, jsonResources, item.Name);
            }
        }

        // Reads are serial: repositories can share a scoped DbContext.
        var effective = await loader.LoadAsync(resource, selected, includeParents: true);
        var rows = await translations.GetListAsync(t => t.ResourceName == resourceName && t.Culture == name);
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            overrides[row.Key] = row.Value;
        }

        var keys = baseline.Keys.Concat(effective.Keys).Concat(overrides.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(key => string.IsNullOrEmpty(search) || key.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(key => key, StringComparer.Ordinal).ToArray();

        var skip = ((long)pagination.PageNumber - 1) * pagination.PageSize;
        var entries = keys.Skip((int)Math.Min(skip, keys.Length)).Take(pagination.PageSize).Select(key =>
        {
            effective.TryGetValue(key, out var value);
            baseline.TryGetValue(key, out var jsonValue);
            var hasOverride = overrides.TryGetValue(key, out var overrideValue);
            return new TranslationEntryDto(key, value, jsonValue, overrideValue, hasOverride);
        }).ToList();

        return new PagedResult<TranslationEntryDto>(entries, new(keys.Length, pagination.PageSize, pagination.PageNumber));
    }
}
