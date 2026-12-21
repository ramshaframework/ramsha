using System.Reflection;
using Ramsha;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Extension methods for property-injected activation and lazy service resolution.
/// </summary>
public static class ServiceProviderExtensions
{
    /// <summary>Constructs <typeparamref name="T"/> via DI and populates properties marked with <see cref="InjectableAttribute"/>.</summary>
    public static T CreateInstanceWithPropInjection<T>(this IServiceProvider provider)
    {
        var instance = ActivatorUtilities.CreateInstance<T>(provider);

        foreach (var prop in GetInjectableProperties(typeof(T)))
        {
            var attribute = prop.GetCustomAttribute<InjectableAttribute>();
            object? value = attribute?.ServiceKey != null
                ? provider.GetKeyedService(prop.PropertyType, attribute.ServiceKey)
                : provider.GetService(prop.PropertyType);

            if (value != null)
            {
                prop.SetValue(instance, value);
            }
        }

        return instance;
    }

    /// <summary>Constructs <paramref name="type"/> via DI and populates properties marked with <see cref="InjectableAttribute"/>.</summary>
    public static object CreateInstanceWithPropInjection(this IServiceProvider provider, Type type)
    {
        var instance = ActivatorUtilities.CreateInstance(provider, type);

        foreach (var prop in GetInjectableProperties(type))
        {
            var attribute = prop.GetCustomAttribute<InjectableAttribute>();
            object? value = attribute?.ServiceKey != null
                ? provider.GetKeyedService(prop.PropertyType, attribute.ServiceKey)
                : provider.GetService(prop.PropertyType);

            if (value != null)
            {
                prop.SetValue(instance, value);
            }
        }

        return instance;
    }

    private static IEnumerable<PropertyInfo> GetInjectableProperties(Type type)
    {
        return type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite && p.IsDefined(typeof(InjectableAttribute), true));
    }

    /// <summary>Returns a <see cref="Lazy{T}"/> wrapper that resolves <typeparamref name="T"/> on demand.</summary>
    public static Lazy<T> GetLazyService<T>(this IServiceProvider serviceProvider) where T : class
    {
        return new GenericLazy<T>(() => serviceProvider.GetService<T>()!);
    }

    /// <summary>Returns a <see cref="Lazy{T}"/> wrapper that resolves keyed <typeparamref name="T"/> on demand.</summary>
    public static Lazy<T> GetLazyKeyedService<T>(this IServiceProvider serviceProvider, object serviceKey) where T : class
    {
        return new GenericLazy<T>(() => serviceProvider.GetKeyedService<T>(serviceKey)!);
    }

    /// <summary>Returns a <see cref="Lazy{T}"/> wrapper that resolves required <typeparamref name="T"/> on demand.</summary>
    public static Lazy<T> GetLazyRequiredService<T>(this IServiceProvider serviceProvider) where T : class
    {
        return new GenericLazy<T>(() => serviceProvider.GetRequiredService<T>());
    }

    /// <summary>Returns a <see cref="Lazy{T}"/> wrapper that resolves required keyed <typeparamref name="T"/> on demand.</summary>
    public static Lazy<T> GetLazyRequiredKeyedService<T>(this IServiceProvider serviceProvider, object serviceKey) where T : class
    {
        return new GenericLazy<T>(() => serviceProvider.GetRequiredKeyedService<T>(serviceKey));
    }
}
