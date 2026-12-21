namespace Ramsha.Authorization;

/// <summary>
/// Evaluates a permission assignment for a specific provider scope (for example, <c>U</c> or <c>R</c>).
/// </summary>
public interface IPermissionValueResolver
{
    /// <summary>
    /// Gets the unique logical provider name identifying this resolver.
    /// </summary>
    string GetProviderName();

    /// <summary>
    /// Evaluates the permission status for <paramref name="context"/>.
    /// </summary>
    /// <param name="context">The permission and authenticated principal to evaluate.</param>
    Task<PermissionStatus> ResolveAsync(PermissionResolveContext context);
}

/// <summary>
/// Convenience base class for <see cref="IPermissionValueResolver"/> implementations.
/// </summary>
/// <param name="providerName">The unique logical provider name.</param>
public abstract class PermissionValueResolver(string providerName) : IPermissionValueResolver
{
    /// <inheritdoc />
    public string GetProviderName() => providerName;

    /// <inheritdoc />
    public abstract Task<PermissionStatus> ResolveAsync(PermissionResolveContext context);
}
