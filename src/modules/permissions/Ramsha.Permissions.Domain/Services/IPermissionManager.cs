using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Domain service contract for querying and mutating stored permission assignments.
/// </summary>
public interface IPermissionManager
{
    /// <summary>Gets assignment state for a single permission on a provider target.</summary>
    Task<PermissionInfo> GetAsync(string name, string providerName, string providerKey);

    /// <summary>Gets assignment state for all declared permissions on a provider target.</summary>
    Task<List<PermissionInfo>> GetAllAsync(string providerName, string providerKey);

    /// <summary>Assigns a single permission to a provider target.</summary>
    Task<IRamshaResult> AssignAsync(string name, string providerName, string providerKey);

    /// <summary>Applies a batch of permission assignment changes in an independent transaction.</summary>
    Task<IRamshaResult> UpdateAsync(
        string providerName,
        string providerKey,
        IReadOnlyList<PermissionInput> permissions,
        CancellationToken cancellationToken = default);

    /// <summary>Revokes a single permission from a provider target.</summary>
    Task<IRamshaResult> RevokeAsync(string name, string providerName, string providerKey);
}
