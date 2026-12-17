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

    /// <summary>Custom loaders must implement selective reads before supporting static/dynamic bundles.</summary>
    Task<Dictionary<string, string>> LoadAsync(ResourceDefinition resource, CultureInfo culture, LocalizationResourceReadOptions options)
        => options.IncludeBases && options.IncludeDynamics
            ? LoadAsync(resource, culture, options.IncludeParents)
            : throw new NotSupportedException("This resource loader does not support selective reads.");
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

    public Task<Dictionary<string, string>> LoadAsync(ResourceDefinition resource, CultureInfo culture, bool includeParents)
        => LoadAsync(resource, culture, new LocalizationResourceReadOptions(IncludeParents: includeParents));

    public async Task<Dictionary<string, string>> LoadAsync(
        ResourceDefinition resource, CultureInfo culture, LocalizationResourceReadOptions read)
    {
        var cultureName = string.IsNullOrEmpty(culture.Name) ? _options.DefaultLanguage.Culture : culture.Name;
        culture = CultureInfo.GetCultureInfo(cultureName);
        IReadOnlyList<ResourceDefinition> resources = read.IncludeBases ? ResolveResourceHierarchy(resource) : [resource];
        // Watch before the cache lookup: a warm distributed cache must not prevent
        // this process from subscribing to physical resource changes.
        using (var scope = _scopeFactory.CreateScope())
        {
            foreach (var store in GetStores(scope.ServiceProvider))
                if ((read.IncludeDynamics || !store.IsDynamic) && store is ILocalizationResourceChangeTracker tracker)
                    tracker.Watch(resources.Where(r => !ShouldSkipStore(store.GetName(), r.Stores.ToList())).ToArray());
        }
        // Keep the existing default cache key, isolating non-default projections.
        var cacheKey = $"{resource.Name}-{cultureName}-{read.IncludeParents}";
        if (!read.IncludeBases || !read.IncludeDynamics)
            cacheKey += $"-bases:{read.IncludeBases}-dynamic:{read.IncludeDynamics}";
        return await _cache.GetOrCreateAsync(cacheKey,
            async _ => await LoadFromStoresAsync(resource, resources, culture, read.IncludeParents, read.IncludeDynamics),
            new RamshaCacheEntryOptions
            {
                Expiration = _options.ResourcesCacheExpiration,
                LocalCacheExpiration = _options.ResourcesLocalCacheExpiration
            },
            [LocalizationResourcesCacheTag, ResourceTagPrefix + resource.Name, CultureTagPrefix + cultureName,
                ..resources.Select(x => ResourceTagPrefix + x.Name)]);
    }

    public async Task<Dictionary<string, string>> LoadFromStoresAsync(
        ResourceDefinition resource,
        IReadOnlyList<ResourceDefinition> resources,
        CultureInfo culture,
        bool includeParents)
        => await LoadFromStoresAsync(resource, resources, culture, includeParents, includeDynamics: true);

    private async Task<Dictionary<string, string>> LoadFromStoresAsync(
        ResourceDefinition resource, IReadOnlyList<ResourceDefinition> resources,
        CultureInfo culture, bool includeParents, bool includeDynamics)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        await using var scope = _scopeFactory.CreateAsyncScope();
        var stores = GetStores(scope.ServiceProvider).Where(store => includeDynamics || !store.IsDynamic).ToList();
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

    public IReadOnlyList<ResourceDefinition> ResolveResourceHierarchy(ResourceDefinition root)
        => _options.Resources.GetHierarchy(root);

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
