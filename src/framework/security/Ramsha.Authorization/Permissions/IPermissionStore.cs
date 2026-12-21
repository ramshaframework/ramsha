namespace Ramsha.Authorization;

/// <summary>
/// Persisted store queried for positive permission assignments within a provider scope.
/// </summary>
public interface IPermissionStore
{
    /// <summary>
    /// Checks whether <paramref name="permissionName"/> is assigned for the given provider name and key.
    /// </summary>
    /// <param name="permissionName">The permission name.</param>
    /// <param name="providerName">The provider scope name.</param>
    /// <param name="providerKey">The provider scope key.</param>
    Task<bool> IsAssignedAsync(
        string permissionName,
        string providerName,
        string providerKey);
}
