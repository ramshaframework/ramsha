using Microsoft.Extensions.DependencyInjection;

namespace Ramsha;

/// <summary>
/// Extension methods for registering and retrieving <see cref="ObjectAccessor{T}"/> singletons.
/// </summary>
public static class ObjectAccessorExtensions
{
    /// <summary>Registers an <see cref="ObjectAccessor{T}"/> if one is not already registered, otherwise returns the existing instance.</summary>
    public static ObjectAccessor<T> TryAddObjectAccessor<T>(this IServiceCollection services)
    {
        if (services.Any(s => s.ServiceType == typeof(ObjectAccessor<T>)))
        {
            return services.GetSingletonInstance<ObjectAccessor<T>>();
        }

        return services.AddObjectAccessor<T>();
    }

    /// <summary>Registers an empty <see cref="ObjectAccessor{T}"/> singleton.</summary>
    public static ObjectAccessor<T> AddObjectAccessor<T>(this IServiceCollection services)
    {
        return services.AddObjectAccessor(new ObjectAccessor<T>());
    }

    /// <summary>Registers an <see cref="ObjectAccessor{T}"/> singleton initialized with <paramref name="obj"/>.</summary>
    public static ObjectAccessor<T> AddObjectAccessor<T>(this IServiceCollection services, T obj)
    {
        return services.AddObjectAccessor(new ObjectAccessor<T>(obj));
    }

    /// <summary>Registers the provided <see cref="ObjectAccessor{T}"/> instance as a singleton.</summary>
    public static ObjectAccessor<T> AddObjectAccessor<T>(this IServiceCollection services, ObjectAccessor<T> accessor)
    {
        if (services.Any(s => s.ServiceType == typeof(ObjectAccessor<T>)))
        {
            throw new Exception("An object accessor is registered before for type: " + typeof(T).AssemblyQualifiedName);
        }

        // Add to the beginning for fast retrieve
        services.Insert(0, ServiceDescriptor.Singleton(typeof(ObjectAccessor<T>), accessor));
        services.Insert(0, ServiceDescriptor.Singleton(typeof(IObjectAccessor<T>), accessor));

        return accessor;
    }

    /// <summary>Returns the object stored in the registered <see cref="IObjectAccessor{T}"/>, or <see langword="null"/> if absent.</summary>
    public static T? GetObjectOrNull<T>(this IServiceCollection services)
        where T : class
    {
        return services.GetSingletonInstanceOrNull<IObjectAccessor<T>>()?.Value;
    }

    /// <summary>Returns the object stored in the registered <see cref="IObjectAccessor{T}"/>, throwing if missing.</summary>
    public static T GetObject<T>(this IServiceCollection services)
        where T : class
    {
        return services.GetObjectOrNull<T>()
            ?? throw new Exception($"Could not find an object of {typeof(T).AssemblyQualifiedName} in services. Be sure that you have used AddObjectAccessor before!");
    }
}
