using System.Globalization;
using Microsoft.Extensions.Options;
using Ramsha.Common.Application;
using Ramsha.Localization;
using Ramsha.Translations.Contracts;
using Ramsha.Translations.Domain;

namespace Ramsha.Translations.Application;

public class TranslationEditorService(
    IOptions<RamshaLocalizationOptions> options,
    IRamshaResourcesLoader loader,
    JsonLocalizationResourcesStore jsonStore,
    ILanguageRepository languages,
    ITranslationRepository translations) : RamshaService, ITranslationEditorService
{
    public async Task<IRamshaResult> GetAsync(string resourceName, string culture, PaginationParams pagination, string? search = null)
    {
        if (string.IsNullOrWhiteSpace(resourceName) || !options.Value.Resources.TryGetValue(resourceName, out var resource))
            return NotFound(message: "Unknown localization resource.");
        if (pagination.PageNumber < 1 || pagination.PageSize is < 1 or > 200)
            return Invalid(message: "PageNumber must be positive and PageSize must be between 1 and 200.");
        CultureInfo selected;
        try { selected = CultureInfo.GetCultureInfo(culture ?? string.Empty); }
        catch (CultureNotFoundException) { return Invalid(message: "Invalid culture."); }
        if (selected.Name.Length == 0) return Invalid(message: "Invalid culture.");
        var name = selected.Name;
        // Administrators can prepare inactive languages, unlike UI resource reads.
        if (await languages.FindAsync(l => l.Culture == name) is null)
            return NotFound(message: "Unknown language.");

        var hierarchy = options.Value.Resources.GetHierarchy(resource);
        var baseline = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var cultures = new Stack<CultureInfo>();
        for (var current = selected; current != CultureInfo.InvariantCulture; current = current.Parent)
            cultures.Push(current);
        var jsonResources = hierarchy.Where(r => r.Stores.Count == 0 || r.Stores.Contains(jsonStore.GetName())).ToArray();
        foreach (var item in cultures)
            if (jsonResources.Length > 0)
                await jsonStore.FillAsync(baseline, resource, jsonResources, item.Name);

        // Reads are serial: repositories can share a scoped DbContext.
        var effective = await loader.LoadAsync(resource, selected, includeParents: true);
        var rows = await translations.GetListAsync(t => t.ResourceName == resourceName && t.Culture == name);
        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows) overrides[row.Key] = row.Value;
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
