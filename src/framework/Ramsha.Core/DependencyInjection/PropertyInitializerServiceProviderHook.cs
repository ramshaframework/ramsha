using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ramsha;

/// <summary>
/// <see cref="IServiceProviderHook"/> that populates unset <see cref="InjectableAttribute"/> properties after resolution.
/// </summary>
public sealed class PropertyInitializerServiceProviderHook : IServiceProviderHook
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PropertyInitializerServiceProviderHook> _logger;

    /// <summary>Initializes a new instance of <see cref="PropertyInitializerServiceProviderHook"/>.</summary>
    public PropertyInitializerServiceProviderHook(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _logger = serviceProvider.GetRequiredService<ILogger<PropertyInitializerServiceProviderHook>>();
    }

    /// <inheritdoc />
    public void ServiceResolved(Type serviceType, object service)
        => ServiceResolved(_serviceProvider, serviceType, service);

    /// <inheritdoc />
    public void ServiceResolved(IServiceProvider provider, Type serviceType, object service)
    {
        foreach (var prop in service.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.SetProperty | BindingFlags.GetProperty))
        {
            var injectPropertyAttribute = prop.GetCustomAttribute<InjectableAttribute>();

            if (injectPropertyAttribute != null && prop.CanRead && prop.CanWrite && prop.GetIndexParameters().Length == 0)
            {
                if (prop.GetValue(service) == null)
                {
                    _logger.LogDebug($"ServiceResolved: serviceType = {serviceType}, setting {prop.Name}");
                    var propertyService = provider.GetRequiredKeyedService(prop.PropertyType, injectPropertyAttribute.ServiceKey);
                    prop.SetValue(service, propertyService);
                }
            }
        }
    }
}
