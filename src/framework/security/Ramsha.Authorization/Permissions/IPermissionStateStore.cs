namespace Ramsha.Authorization;

/// <summary>
/// Optional direct stored state. <see cref="PermissionStatus.Deny"/> is consumed inside a scope chain,
/// not returned as a global veto by the built-in organization resolvers.
/// </summary>
public interface IPermissionStateStore
{
    /// <summary>
    /// Returns the explicit stored <see cref="PermissionStatus"/> for the given permission and provider key.
    /// </summary>
    /// <param name="permissionName">The permission name.</param>
    /// <param name="providerName">The provider scope name.</param>
    /// <param name="providerKey">The provider scope key.</param>
    Task<PermissionStatus> GetStateAsync(string permissionName, string providerName, string providerKey);
}

/// <summary>
/// Extension methods adapting legacy positive-only <see cref="IPermissionStore"/> implementations to tri-state reads.
/// </summary>
public static class PermissionStateStoreExtensions
{
    /// <summary>
    /// Legacy stores contain positive grants only.
    /// </summary>
    /// <param name="store">The permission store to query.</param>
    /// <param name="permissionName">The permission name.</param>
    /// <param name="providerName">The provider scope name.</param>
    /// <param name="providerKey">The provider scope key.</param>
    public static async Task<PermissionStatus> GetDirectStateAsync(
        this IPermissionStore store,
        string permissionName,
        string providerName,
        string providerKey)
        => store is IPermissionStateStore states
            ? await states.GetStateAsync(permissionName, providerName, providerKey)
            : await store.IsAssignedAsync(permissionName, providerName, providerKey)
                ? PermissionStatus.Allow
                : PermissionStatus.None;
}
