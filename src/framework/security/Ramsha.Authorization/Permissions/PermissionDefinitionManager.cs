namespace Ramsha.Authorization;

/// <summary>
/// High-level reader for registered permission and permission group definitions.
/// </summary>
public interface IPermissionDefinitionManager
{
    /// <summary>
    /// Returns the permission definition with the specified name, or <see langword="null"/>.
    /// </summary>
    /// <param name="permissionName">The permission name.</param>
    Task<PermissionDefinition?> GetPermissionAsync(string permissionName);

    /// <summary>
    /// Returns all registered permission definitions.
    /// </summary>
    Task<IReadOnlyList<PermissionDefinition>> GetPermissionsAsync();

    /// <summary>
    /// Returns the permission group definition with the specified name, or <see langword="null"/>.
    /// </summary>
    /// <param name="groupName">The permission group name.</param>
    Task<PermissionGroupDefinition?> GetGroupAsync(string groupName);

    /// <summary>
    /// Returns all registered permission group definitions.
    /// </summary>
    Task<IReadOnlyList<PermissionGroupDefinition>> GetGroupsAsync();
}

/// <summary>
/// Default <see cref="IPermissionDefinitionManager"/> delegating to <see cref="IPermissionDefinitionStore"/>.
/// </summary>
/// <param name="memoryDefinitions">The underlying permission definition store.</param>
public class PermissionDefinitionManager(IPermissionDefinitionStore memoryDefinitions) : IPermissionDefinitionManager
{
    /// <inheritdoc />
    public async Task<PermissionDefinition?> GetPermissionAsync(string permissionName)
    {
        return await memoryDefinitions.GetPermissionAsync(permissionName);
    }

    /// <inheritdoc />
    public async Task<PermissionGroupDefinition?> GetGroupAsync(string groupName)
    {
        return await memoryDefinitions.GetGroupAsync(groupName);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PermissionGroupDefinition>> GetGroupsAsync()
    {
        return await memoryDefinitions.GetGroupsAsync();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PermissionDefinition>> GetPermissionsAsync()
    {
        return await memoryDefinitions.GetPermissionsAsync();
    }
}
