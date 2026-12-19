using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Caching;

namespace Ramsha.Tests;

public sealed class FrameworkCacheTests
{
    [Fact]
    public async Task Tagged_Set_and_GetOrCreate_entries_are_both_invalidated_without_touching_other_tags()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddHybridCache();
        using var provider = services.BuildServiceProvider();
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
        var services = new ServiceCollection().AddLogging(); services.AddHybridCache();
        using var provider = services.BuildServiceProvider();
        var cache = new RamshaCache(provider.GetRequiredService<HybridCache>());
        await cache.SetAsync("ordinary", 42);
        Assert.Equal(42, await cache.GetOrCreateAsync("ordinary", _ => ValueTask.FromResult(0)));
    }
}
