using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Caching;

namespace Ramsha.Localization;

/// <summary>
/// Loads and caches merged localization entries across resource hierarchies, cultures, and stores.
/// </summary>
public interface IRamshaResourcesLoader
{
    /// <summary>
    /// Loads localized key/value pairs for <paramref name="resource"/> and <paramref name="culture"/>.
    /// </summary>
    /// <param name="resource">The root resource definition to load.</param>
    /// <param name="culture">The target culture.</param>
    /// <param name="includeParents">Whether to walk parent cultures (for example, <c>en</c> before <c>en-US</c>).</param>
    /// <returns>The merged localization dictionary.</returns>
    Task<Dictionary<string, string>> LoadAsync(
        ResourceDefinition resource,
        CultureInfo culture,
        bool includeParents);

    /// <summary>
    /// Loads localized key/value pairs using selective read options.
    /// Custom loaders must implement selective reads before supporting static/dynamic bundles.
    /// </summary>
    /// <param name="resource">The root resource definition to load.</param>
    /// <param name="culture">The target culture.</param>
    /// <param name="options">Controls for culture fallback, resource inheritance, and dynamic overrides.</param>
    /// <returns>The merged localization dictionary.</returns>
    Task<Dictionary<string, string>> LoadAsync(
        ResourceDefinition resource,
        CultureInfo culture,
        LocalizationResourceReadOptions options)
        => options.IncludeBases && options.IncludeDynamics
            ? LoadAsync(resource, culture, options.IncludeParents)
            : throw new NotSupportedException("This resource loader does not support selective reads.");
}

/// <summary>
/// Default <see cref="IRamshaResourcesLoader"/> implementation with hybrid caching and change-tracker support.
/// </summary>
public class RamshaResourcesLoader : IRamshaResourcesLoader
{
    /// <summary>
    /// Cache tag applied to all cached localization resource entries.
    /// </summary>
    public const string LocalizationResourcesCacheTag = "localizationResources";

    /// <summary>
    /// Cache tag prefix applied per resource name.
    /// </summary>
    public const string ResourceTagPrefix = "resource_";

    /// <summary>
    /// Cache tag prefix applied per culture name.
    /// </summary>
    public const string CultureTagPrefix = "culture_";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IRamshaCache _cache;
    private readonly RamshaLocalizationOptions _options;

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaResourcesLoader"/>.
    /// </summary>
    /// <param name="options">Configured localization options.</param>
    /// <param name="cache">Hybrid cache used to store merged resource dictionaries.</param>
    /// <param name="localizationLanguages">Language provider (retained for constructor compatibility).</param>
    /// <param name="scopeFactory">Scope factory used to resolve scoped resource stores.</param>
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

    /// <inheritdoc />
    public Task<Dictionary<string, string>> LoadAsync(
        ResourceDefinition resource,
        CultureInfo culture,
        bool includeParents)
        => LoadAsync(resource, culture, new LocalizationResourceReadOptions(IncludeParents: includeParents));

    /// <inheritdoc />
    public async Task<Dictionary<string, string>> LoadAsync(
        ResourceDefinition resource,
        CultureInfo culture,
        LocalizationResourceReadOptions read)
    {
        var cultureName = string.IsNullOrEmpty(culture.Name) ? _options.DefaultLanguage.Culture : culture.Name;
        culture = CultureInfo.GetCultureInfo(cultureName);
        IReadOnlyList<ResourceDefinition> resources = read.IncludeBases
            ? ResolveResourceHierarchy(resource)
            : [resource];

        // Watch before the cache lookup: a warm distributed cache must not prevent
        // this process from subscribing to physical resource changes.
        using (var scope = _scopeFactory.CreateScope())
        {
            foreach (var store in GetStores(scope.ServiceProvider))
            {
                if ((read.IncludeDynamics || !store.IsDynamic) && store is ILocalizationResourceChangeTracker tracker)
                {
                    tracker.Watch(resources.Where(r => !ShouldSkipStore(store.GetName(), r.Stores.ToList())).ToArray());
                }
            }
        }

        // Keep the existing default cache key, isolating non-default projections.
        var cacheKey = $"{resource.Name}-{cultureName}-{read.IncludeParents}";
        if (!read.IncludeBases || !read.IncludeDynamics)
        {
            cacheKey += $"-bases:{read.IncludeBases}-dynamic:{read.IncludeDynamics}";
        }

        return await _cache.GetOrCreateAsync(
            cacheKey,
            async _ => await LoadFromStoresAsync(resource, resources, culture, read.IncludeParents, read.IncludeDynamics),
            new RamshaCacheEntryOptions
            {
                Expiration = _options.ResourcesCacheExpiration,
                LocalCacheExpiration = _options.ResourcesLocalCacheExpiration
            },
            [
                LocalizationResourcesCacheTag,
                ResourceTagPrefix + resource.Name,
                CultureTagPrefix + cultureName,
                .. resources.Select(x => ResourceTagPrefix + x.Name)
            ]);
    }

    /// <summary>
    /// Loads entries directly from all registered stores without consulting the cache.
    /// </summary>
    /// <param name="resource">The root resource definition.</param>
    /// <param name="resources">The ordered list of resources to query.</param>
    /// <param name="culture">The target culture.</param>
    /// <param name="includeParents">Whether to include parent cultures before more specific cultures.</param>
    /// <returns>The merged localization dictionary.</returns>
    public async Task<Dictionary<string, string>> LoadFromStoresAsync(
        ResourceDefinition resource,
        IReadOnlyList<ResourceDefinition> resources,
        CultureInfo culture,
        bool includeParents)
        => await LoadFromStoresAsync(resource, resources, culture, includeParents, includeDynamics: true);

    private async Task<Dictionary<string, string>> LoadFromStoresAsync(
        ResourceDefinition resource,
        IReadOnlyList<ResourceDefinition> resources,
        CultureInfo culture,
        bool includeParents,
        bool includeDynamics)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        await using var scope = _scopeFactory.CreateAsyncScope();
        var stores = GetStores(scope.ServiceProvider)
            .Where(store => includeDynamics || !store.IsDynamic)
            .ToList();
        var cultures = new Stack<CultureInfo>();
        var currentCulture = culture == CultureInfo.InvariantCulture
            ? CultureInfo.GetCultureInfo(_options.DefaultLanguage.Culture)
            : culture;
        while (currentCulture != CultureInfo.InvariantCulture)
        {
            cultures.Push(currentCulture);
            if (!includeParents)
            {
                break;
            }

            currentCulture = currentCulture.Parent;
        }

        // General cultures first, then specific cultures override their keys.
        foreach (var item in cultures)
        {
            foreach (var store in stores)
            {
                var filteredResources = resources
                    .Where(res => !ShouldSkipStore(store.GetName(), res.Stores.ToList()))
                    .ToList();
                if (filteredResources.Count == 0)
                {
                    continue;
                }

                await store.FillAsync(result, resource, filteredResources, item.Name);
            }
        }

        return result;
    }

    /// <summary>
    /// Resolves the full dependency-ordered resource hierarchy ending at <paramref name="root"/>.
    /// </summary>
    /// <param name="root">The root resource definition.</param>
    /// <returns>The ordered list of base resources followed by <paramref name="root"/>.</returns>
    public IReadOnlyList<ResourceDefinition> ResolveResourceHierarchy(ResourceDefinition root)
        => _options.Resources.GetHierarchy(root);

    private bool ShouldSkipStore(string store, List<string> allowedStores)
        => allowedStores.Any() && !allowedStores.Contains(store);

    private List<ILocalizationResourceStore> GetStores(IServiceProvider serviceProvider)
    {
        var stores = _options.ResourcesStores
            .Select(type => (ILocalizationResourceStore)serviceProvider.GetRequiredService(type))
            .ToList();

        var multipleStores = stores.GroupBy(p => p.GetName()).FirstOrDefault(x => x.Count() > 1);
        if (multipleStores != null)
        {
            throw new Exception("Duplicate LocalizationResource stores name detected");
        }

        return stores;
    }
}
