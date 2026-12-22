using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>
/// Application service contract for reading and managing permission assignments, providers, and definitions.
/// </summary>
public interface IPermissionsService
{
    /// <summary>Gets assignment state for a single permission on a provider target.</summary>
    Task<RamshaResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey);

    /// <summary>Gets assignment state for all declared permissions on a provider target.</summary>
    Task<RamshaResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey);

    /// <summary>Assigns a permission to a provider target.</summary>
    Task<IRamshaResult> AssignAsync(string permissionName, string providerName, string providerKey);

    /// <summary>Applies a batch of permission assignment changes to a provider target.</summary>
    Task<IRamshaResult> UpdateAsync(UpdatePermissionsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Revokes a permission assignment from a provider target.</summary>
    Task<IRamshaResult> RevokeAsync(string permissionName, string providerName, string providerKey);

    /// <summary>Lists registered permission providers and their management availability.</summary>
    Task<IReadOnlyList<PermissionProviderDto>> GetProvidersAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Returns the grouped permission editor view model for a provider target.</summary>
    Task<PermissionEditorDto> GetEditorAsync(string providerName, string providerKey, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>Lists all declared permission definitions with localized metadata.</summary>
    Task<IReadOnlyList<PermissionDefinitionDto>> GetDefinitionsAsync(CancellationToken cancellationToken = default);
}
