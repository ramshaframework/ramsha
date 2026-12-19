using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.Tests;

public sealed class FrameworkServiceProviderTests
{
    [Fact]
    public void Scopes_share_singletons_isolate_scoped_services_and_release_owned_resources_once()
    {
        var services = new ServiceCollection();
        services.AddSingleton<SingletonProbe>().AddScoped<ScopedProbe>();
        var root = services.BuildRamshaServiceProvider();
        var singleton = root.GetRequiredService<SingletonProbe>();
        Assert.Throws<InvalidOperationException>(() => root.GetRequiredService<ScopedProbe>());
        ScopedProbe first;
        using (var scope = root.CreateScope())
        {
            first = scope.ServiceProvider.GetRequiredService<ScopedProbe>();
            Assert.Same(first, scope.ServiceProvider.GetRequiredService<ScopedProbe>());
            Assert.Same(singleton, scope.ServiceProvider.GetRequiredService<SingletonProbe>());
        }
        Assert.Equal(1, first.Disposals);
        using (var scope = root.CreateScope())
            Assert.NotSame(first, scope.ServiceProvider.GetRequiredService<ScopedProbe>());
        ((IDisposable)root).Dispose(); ((IDisposable)root).Dispose();
        Assert.Equal(1, singleton.Disposals);
        Assert.Throws<ObjectDisposedException>(() => root.GetRequiredService<SingletonProbe>());
    }

    [Fact]
    public async Task Async_scopes_and_root_dispose_async_only_services()
    {
        var services = new ServiceCollection().AddSingleton<AsyncSingleton>().AddScoped<AsyncScoped>();
        var root = services.BuildRamshaServiceProvider();
        var singleton = root.GetRequiredService<AsyncSingleton>();
        AsyncScoped scoped;
        await using (var scope = root.CreateAsyncScope()) scoped = scope.ServiceProvider.GetRequiredService<AsyncScoped>();
        Assert.Equal(1, scoped.Disposals); Assert.Equal(0, singleton.Disposals);
        await ((IAsyncDisposable)root).DisposeAsync(); await ((IAsyncDisposable)root).DisposeAsync();
        Assert.Equal(1, singleton.Disposals);
    }

    [Fact]
    public void Scoped_resolutions_keep_property_hooks_and_factory_resolver()
    {
        var seen = new List<Type>();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<ScopedProbe>().AddTransient<Consumer>();
        services.AddSingleton<IServiceProviderHook, PropertyInitializerServiceProviderHook>();
        services.AddSingleton<IServiceProviderHook>(new LegacyHook(seen));
        var root = services.BuildRamshaServiceProvider(resolver: new AliasResolver());
        using var owner = (IDisposable)root;
        using var scope = root.CreateScope();
        var consumer = scope.ServiceProvider.GetRequiredService<Consumer>();
        Assert.Same(scope.ServiceProvider, consumer.Services);
        Assert.Same(scope.ServiceProvider.GetRequiredService<ScopedProbe>(), consumer.Probe);
        Assert.Same(consumer.Probe, scope.ServiceProvider.GetRequiredService<IAlias>());
        Assert.Contains(typeof(Consumer), seen);
        Assert.Contains(typeof(ScopedProbe), seen);
    }

    [Fact]
    public void Singleton_property_injection_cannot_capture_a_child_scope()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<ScopedProbe>().AddSingleton<Consumer>();
        services.AddSingleton<IServiceProviderHook, PropertyInitializerServiceProviderHook>();
        var root = services.BuildRamshaServiceProvider();
        using var owner = (IDisposable)root;
        using var scope = root.CreateScope();
        Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<Consumer>());
    }

    [Fact]
    public void Service_detection_matches_native_DI_for_generics_enumerables_and_keyed_services()
    {
        var services = new ServiceCollection();
        services.AddTransient(typeof(IBox<>), typeof(Box<>));
        services.AddKeyedSingleton<SingletonProbe>("key");
        var root = services.BuildRamshaServiceProvider();
        using var owner = (IDisposable)root;
        var detector = root.GetRequiredService<IServiceProviderIsService>();
        Assert.True(detector.IsService(typeof(IBox<int>)));
        Assert.True(detector.IsService(typeof(IEnumerable<IDisposable>)));
        Assert.False(detector.IsService(typeof(IBox<>)));
        var keyed = root.GetRequiredService<IServiceProviderIsKeyedService>();
        Assert.True(keyed.IsKeyedService(typeof(SingletonProbe), "key"));
        Assert.False(keyed.IsKeyedService(typeof(SingletonProbe), "missing"));
        using var scope = root.CreateScope();
        Assert.Same(root.GetRequiredKeyedService<SingletonProbe>("key"), scope.ServiceProvider.GetRequiredKeyedService<SingletonProbe>("key"));
    }

    public interface IAlias { }
    public sealed class ScopedProbe : IAlias, IDisposable { public int Disposals; public void Dispose() => Disposals++; }
    public sealed class SingletonProbe : IDisposable { public int Disposals; public void Dispose() => Disposals++; }
    public sealed class AsyncSingleton : IAsyncDisposable { public int Disposals; public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; } }
    public sealed class AsyncScoped : IAsyncDisposable { public int Disposals; public ValueTask DisposeAsync() { Disposals++; return ValueTask.CompletedTask; } }
    public sealed class Consumer
    {
        [Injectable] public ScopedProbe Probe { get; set; } = null!;
        [Injectable] public IServiceProvider Services { get; set; } = null!;
    }
    public interface IBox<T> { }
    public sealed class Box<T> : IBox<T> { }
    private sealed class AliasResolver : IServiceProviderResolver
    {
        public object? Resolve(IKeyedServiceProvider provider, Type type, object? key)
            => type == typeof(IAlias) && key is null ? provider.GetRequiredService<ScopedProbe>() : null;
    }
    private sealed class LegacyHook(List<Type> seen) : IServiceProviderHook
    { public void ServiceResolved(Type serviceType, object service) => seen.Add(serviceType); }
}
