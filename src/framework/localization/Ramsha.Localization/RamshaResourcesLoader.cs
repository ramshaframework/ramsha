using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Caching;

namespace Ramsha.Localization;


public interface IRamshaResourcesLoader
{
    Task<Dictionary<string, string>> LoadAsync(
        ResourceDefinition resource,
        CultureInfo culture,
        bool includeParents);
}

public class RamshaResourcesLoader : IRamshaResourcesLoader
{
    public const string LocalizationResourcesCacheTag = "localizationResources";
    public const string ResourceTagPrefix = "resource_";
    public const string CultureTagPrefix = "culture_";
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IRamshaCache _cache;
    private readonly RamshaLocalizationOptions _options;
    public RamshaResourcesLoader(
        IOptions<RamshaLocalizationOptions> options,
        IRamshaCache cache,
        ILocalizationLanguagesProvider localizationLanguages,
         IServiceScopeFactory scopeFactory)
    {
        _options = options.Value;
        _cache = cache;
        _scopeFactory = scopeFactory;
    }

    public async Task<Dictionary<string, string>> LoadAsync(
        ResourceDefinition resource,
       CultureInfo culture,
       bool includeParents)
    {
        var cultureName = string.IsNullOrEmpty(culture.Name)
            ? _options.DefaultLanguage.Culture
            : culture.Name;

        culture = CultureInfo.GetCultureInfo(cultureName);
        var resources = ResolveResourceHierarchy(resource);

        var cacheKey = $"{resource.Name}-{cultureName}-{includeParents}";

        return await _cache.GetOrCreateAsync(
            cacheKey,
            async (cancellationToken) =>
             await LoadFromStoresAsync(resource, resources, culture, includeParents)
            ,
            new RamshaCacheEntryOptions
            {
                Expiration = _options.ResourcesCacheExpiration,
                LocalCacheExpiration = _options.ResourcesLocalCacheExpiration
            },
            [
            LocalizationResourcesCacheTag,
             ResourceTagPrefix+resource.Name,
             CultureTagPrefix+cultureName,
             ..resources.Select(x=> ResourceTagPrefix+x.Name)
             ]
        );
    }

    public async Task<Dictionary<string, string>> LoadFromStoresAsync(
        ResourceDefinition resource,
        IReadOnlyList<ResourceDefinition> resources,
        CultureInfo culture,
        bool includeParents)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        await using var scope = _scopeFactory.CreateAsyncScope();
        var stores = GetStores(scope.ServiceProvider);
        var cultures = new Stack<CultureInfo>();
        var currentCulture = culture == CultureInfo.InvariantCulture
            ? CultureInfo.GetCultureInfo(_options.DefaultLanguage.Culture)
            : culture;
        while (currentCulture != CultureInfo.InvariantCulture)
        {
            cultures.Push(currentCulture);
            if (!includeParents) break;
            currentCulture = currentCulture.Parent;
        }

        // General cultures first, then specific cultures override their keys.
        foreach (var item in cultures)
        {
            foreach (var store in stores)
            {
                var filteredResources = resources.Where(res => !ShouldSkipStore(store.GetName(), res.Stores.ToList())).ToList();
                if (filteredResources.Count == 0) continue;
                await store.FillAsync(result, resource, filteredResources, item.Name);
            }
        }

        return result;
    }

    public IReadOnlyList<ResourceDefinition> ResolveResourceHierarchy(
        ResourceDefinition root)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var ordered = new List<ResourceDefinition>();

        void Visit(ResourceDefinition current)
        {
            if (visiting.Contains(current.Name))
                throw new InvalidOperationException($"Circular localization resource dependency: {current.Name}");
            if (visited.Contains(current.Name)) return;
            visiting.Add(current.Name);
            foreach (var name in current.Extends)
            {
                if (!_options.Resources.TryGetValue(name, out var parent))
                    throw new InvalidOperationException($"Resource '{current.Name}' extends unknown resource '{name}'.");
                Visit(parent);
            }
            visiting.Remove(current.Name);
            visited.Add(current.Name);
            ordered.Add(current);
        }

        Visit(root);
        return ordered;
    }


    private bool ShouldSkipStore(string store, List<string> allowedStores)
    => allowedStores.Any() &&
            !allowedStores.Contains(store);


    private List<ILocalizationResourceStore> GetStores(IServiceProvider serviceProvider)
    {
        var stores = _options
            .ResourcesStores
            .Select(type => (ILocalizationResourceStore)serviceProvider.GetRequiredService(type))
            .ToList();

        var multipleStores = stores.GroupBy(p => p.GetName()).FirstOrDefault(x => x.Count() > 1);
        if (multipleStores != null)
        {
            throw new Exception($"Duplicate LocalizationResource stores name detected");
        }

        return stores;
    }
}
