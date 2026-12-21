namespace Ramsha.Common.Domain;

/// <summary>
/// Convenience extensions for resolving connection strings using <see cref="ConnectionStringAttribute"/>.
/// </summary>
public static class ConnectionStringResolverExtensions
{
    /// <summary>Resolves the connection string associated with <typeparamref name="T"/>.</summary>
    public static Task<string?> ResolveAsync<T>(this IConnectionStringResolver services)
    {
        return services.ResolveAsync(ConnectionStringAttribute.GetNameOrNull<T>());
    }

    /// <summary>Resolves the connection string associated with <paramref name="type"/>.</summary>
    public static Task<string?> ResolveAsync(this IConnectionStringResolver services, Type type)
    {
        return services.ResolveAsync(ConnectionStringAttribute.GetNameOrNull(type));
    }
}
