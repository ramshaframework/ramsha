using System.Collections;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ramsha;

[DebuggerDisplay("ServiceDescriptors = {_services.Count}, Extended")]
internal sealed class RamshaServiceProvider : IRamshaServiceProvider, IEnumerable<ServiceDescriptor>, IDisposable, IAsyncDisposable
{
    private readonly IServiceCollection _services;
    private readonly IServiceProvider _provider;
    private readonly IDisposable _owner;
    private readonly IServiceProviderResolver? _extraResolver;
    private readonly RamshaServiceProvider _root;
    private readonly ILogger<RamshaServiceProvider> _logger;
    private int _disposed;
    private static readonly Type[] SelfTypes =
    [
        typeof(IRamshaServiceProvider),
        typeof(IServiceProvider),
        typeof(IKeyedServiceProvider),
        typeof(IServiceProviderIsService),
        typeof(IServiceProviderIsKeyedService),
        typeof(ISupportRequiredService),
        typeof(IServiceScopeFactory)
    ];

    public RamshaServiceProvider(IServiceCollection services, ServiceProviderOptions? options = null, IServiceProviderResolver? resolver = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        var root = services.BuildServiceProvider(options ?? RamshaServiceProviderFactory.DefaultServiceProviderOptions);
        _provider = root;
        _owner = root;
        _root = this;
        _extraResolver = resolver;
        _logger = root.GetService<ILogger<RamshaServiceProvider>>() ?? NullLogger<RamshaServiceProvider>.Instance;
    }

    private RamshaServiceProvider(RamshaServiceProvider parent, IServiceScope scope)
    {
        _services = parent._services;
        _provider = scope.ServiceProvider;
        _owner = scope;
        _root = parent._root;
        _extraResolver = parent._extraResolver;
        _logger = parent._logger;
    }

    private void CheckDisposed()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0 || Volatile.Read(ref _root._disposed) != 0, this);
    }

    public object? GetKeyedService(Type serviceType, object? serviceKey)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        CheckDisposed();
        if (serviceKey is null && SelfTypes.Contains(serviceType))
        {
            return this;
        }

        _logger.LogDebug("Resolving {ServiceType} with key {ServiceKey}", serviceType, serviceKey);
        object? service = null;
        foreach (var resolver in _provider.GetServices<IServiceProviderResolver>())
        {
            service = resolver.Resolve((IKeyedServiceProvider)_provider, serviceType, serviceKey);
            if (service is not null)
            {
                break;
            }
        }

        service ??= _extraResolver?.Resolve((IKeyedServiceProvider)_provider, serviceType, serviceKey);
        service ??= ((IKeyedServiceProvider)_provider).GetKeyedService(serviceType, serviceKey);
        if (service is null)
        {
            return null;
        }

        // Property injection must not capture a child scope in a singleton merely
        // because the singleton happened to be first requested from that scope.
        var descriptor = _services.LastOrDefault(d => Equals(d.ServiceKey, serviceKey) &&
            (d.ServiceType == serviceType || (serviceType.IsConstructedGenericType && d.ServiceType == serviceType.GetGenericTypeDefinition())));
        var hookProvider = descriptor?.Lifetime == ServiceLifetime.Singleton ? _root : this;
        foreach (var hook in hookProvider._provider.GetServices<IServiceProviderHook>())
        {
            hook.ServiceResolved(hookProvider, serviceType, service);
        }

        return service;
    }

    public object GetRequiredKeyedService(Type serviceType, object? serviceKey)
        => GetKeyedService(serviceType, serviceKey)
            ?? throw new InvalidOperationException($"No service for type '{serviceType}' has been registered.");

    public object? GetService(Type serviceType) => GetKeyedService(serviceType, null);
    public object GetRequiredService(Type serviceType) => GetRequiredKeyedService(serviceType, null);
    public bool IsService(Type serviceType) => IsKeyedService(serviceType, null);

    public bool IsKeyedService(Type serviceType, object? serviceKey)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        CheckDisposed();
        if (serviceKey is null && SelfTypes.Contains(serviceType))
        {
            return true;
        }

        return serviceKey is null
            ? _provider.GetRequiredService<IServiceProviderIsService>().IsService(serviceType)
            : _provider.GetRequiredService<IServiceProviderIsKeyedService>().IsKeyedService(serviceType, serviceKey);
    }

    public IServiceScope CreateScope()
    {
        CheckDisposed();
        var scope = _provider.GetRequiredService<IServiceScopeFactory>().CreateScope();
        try
        {
            return new RamshaServiceScope(new RamshaServiceProvider(this, scope));
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _owner.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (_owner is IAsyncDisposable asyncOwner)
        {
            await asyncOwner.DisposeAsync();
        }
        else
        {
            _owner.Dispose();
        }
    }

    public IEnumerator<ServiceDescriptor> GetEnumerator() => _services.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class RamshaServiceScope(RamshaServiceProvider provider) : IServiceScope, IAsyncDisposable
    {
        public IServiceProvider ServiceProvider => provider;
        public void Dispose() => provider.Dispose();
        public ValueTask DisposeAsync() => provider.DisposeAsync();
    }
}
