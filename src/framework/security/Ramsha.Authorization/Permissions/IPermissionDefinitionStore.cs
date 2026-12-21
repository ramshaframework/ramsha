namespace Ramsha.Authorization;

/// <summary>
/// Read-only catalog of registered permission groups and permission definitions.
/// </summary>
public interface IPermissionDefinitionStore
{
    /// <summary>
    /// Returns all registered permission groups.
    /// </summary>
    Task<IReadOnlyList<PermissionGroupDefinition>> GetGroupsAsync();

    /// <summary>
    /// Returns the permission group with the given name, or <see langword="null"/>.
    /// </summary>
    /// <param name="groupName">The permission group name.</param>
    Task<PermissionGroupDefinition?> GetGroupAsync(string groupName);

    /// <summary>
    /// Returns all registered permission definitions (including nested children).
    /// </summary>
    Task<IReadOnlyList<PermissionDefinition>> GetPermissionsAsync();

    /// <summary>
    /// Returns the permission definition with the given name, or <see langword="null"/>.
    /// </summary>
    /// <param name="permissionName">The permission name.</param>
    Task<PermissionDefinition?> GetPermissionAsync(string permissionName);
}
