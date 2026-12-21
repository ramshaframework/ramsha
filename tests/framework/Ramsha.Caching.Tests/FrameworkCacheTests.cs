using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Caching;

namespace Ramsha.Tests;

public sealed class FrameworkCacheTests
{
    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddHybridCache();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Tagged_Set_and_GetOrCreate_entries_are_both_invalidated_without_touching_other_tags()
    {
        await using var provider = CreateProvider();
        var cache = new RamshaCache(provider.GetRequiredService<HybridCache>());
        await cache.SetAsync("set", "before", tags: ["products"]);
        await cache.GetOrCreateAsync("factory", _ => ValueTask.FromResult("before"), tags: ["products"]);
        await cache.SetAsync("other", "keep", tags: ["customers"]);
        await cache.RemoveByTagAsync("products");
        Assert.Equal("after", await cache.GetOrCreateAsync("set", _ => ValueTask.FromResult("after")));
        Assert.Equal("after", await cache.GetOrCreateAsync("factory", _ => ValueTask.FromResult("after")));
        Assert.Equal("keep", await cache.GetOrCreateAsync("other", _ => ValueTask.FromResult("unexpected")));
    }

    [Fact]
    public async Task Set_without_tags_remains_compatible()
    {
        await using var provider = CreateProvider();
        var cache = new RamshaCache(provider.GetRequiredService<HybridCache>());
        await cache.SetAsync("ordinary", 42);
        Assert.Equal(42, await cache.GetOrCreateAsync("ordinary", _ => ValueTask.FromResult(0)));
    }

    [Fact]
    public async Task RemoveAsync_removes_only_the_target_key()
    {
        await using var provider = CreateProvider();
        var cache = new RamshaCache(provider.GetRequiredService<HybridCache>());
        await cache.SetAsync("k1", "v1");
        await cache.SetAsync("k2", "v2");

        await cache.RemoveAsync("k1");

        Assert.Equal("recreated", await cache.GetOrCreateAsync("k1", _ => ValueTask.FromResult("recreated")));
        Assert.Equal("v2", await cache.GetOrCreateAsync("k2", _ => ValueTask.FromResult("unexpected")));
    }

    [Fact]
    public async Task RemoveByTagAsync_collection_invalidates_all_specified_tags_only()
    {
        await using var provider = CreateProvider();
        var cache = new RamshaCache(provider.GetRequiredService<HybridCache>());
        await cache.SetAsync("a", "1", tags: ["tag-a"]);
        await cache.SetAsync("b", "2", tags: ["tag-b"]);
        await cache.SetAsync("c", "3", tags: ["tag-c"]);

        await cache.RemoveByTagAsync(["tag-a", "tag-b"]);

        Assert.Equal("new-a", await cache.GetOrCreateAsync("a", _ => ValueTask.FromResult("new-a")));
        Assert.Equal("new-b", await cache.GetOrCreateAsync("b", _ => ValueTask.FromResult("new-b")));
        Assert.Equal("3", await cache.GetOrCreateAsync("c", _ => ValueTask.FromResult("unexpected")));
    }

    [Fact]
    public async Task Cache_accepts_custom_RamshaCacheEntryOptions_and_exposes_expected_defaults()
    {
        var defaults = new RamshaCacheEntryOptions();
        Assert.Equal(TimeSpan.FromSeconds(10), defaults.Expiration);
        Assert.Equal(TimeSpan.FromSeconds(5), defaults.LocalCacheExpiration);

        await using var provider = CreateProvider();
        var cache = new RamshaCache(provider.GetRequiredService<HybridCache>());
        var custom = new RamshaCacheEntryOptions
        {
            Expiration = TimeSpan.FromMinutes(2),
            LocalCacheExpiration = TimeSpan.FromMinutes(1)
        };

        await cache.SetAsync("custom-key", "cached", custom);
        Assert.Equal("cached", await cache.GetOrCreateAsync("custom-key", _ => ValueTask.FromResult("fallback"), custom));
    }

    [Fact]
    public void CachingModule_registers_IRamshaCache_and_applies_prepared_options()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddRamsha(r =>
        {
            r.AddModule<CachingModule>();
            r.PrepareOptions<RamshaCachingOptions>(o =>
            {
                o.MaximumKeyLength = 256;
                o.MaximumPayloadBytes = 4096;
                o.DefaultEntryOptions.Expiration = TimeSpan.FromMinutes(5);
                o.DefaultEntryOptions.LocalCacheExpiration = TimeSpan.FromMinutes(2);
            });
        });

        using var provider = services.BuildServiceProvider();
        Assert.IsType<RamshaCache>(provider.GetRequiredService<IRamshaCache>());

        var hybrid = provider.GetRequiredService<IOptions<HybridCacheOptions>>().Value;
        Assert.Equal(256, hybrid.MaximumKeyLength);
        Assert.Equal(4096, hybrid.MaximumPayloadBytes);
        Assert.Equal(TimeSpan.FromMinutes(5), hybrid.DefaultEntryOptions?.Expiration);
        Assert.Equal(TimeSpan.FromMinutes(2), hybrid.DefaultEntryOptions?.LocalCacheExpiration);
    }
}
