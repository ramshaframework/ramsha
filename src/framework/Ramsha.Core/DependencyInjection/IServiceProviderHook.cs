namespace Ramsha;

public interface IServiceProviderHook
{
    void ServiceResolved(Type serviceType, object service);
    /// <summary>The provider owning this resolution. Default keeps existing hooks compatible.</summary>
    void ServiceResolved(IServiceProvider provider, Type serviceType, object service)
        => ServiceResolved(serviceType, service);
}
