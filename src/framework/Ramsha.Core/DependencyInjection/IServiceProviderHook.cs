namespace Ramsha;

/// <summary>
/// Hook invoked after <see cref="IRamshaServiceProvider"/> resolves a service instance.
/// </summary>
public interface IServiceProviderHook
{
    /// <summary>Called when a service instance is resolved.</summary>
    void ServiceResolved(Type serviceType, object service);

    /// <summary>The provider owning this resolution. Default keeps existing hooks compatible.</summary>
    void ServiceResolved(IServiceProvider provider, Type serviceType, object service)
        => ServiceResolved(serviceType, service);
}
