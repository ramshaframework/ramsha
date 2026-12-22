using Ramsha.Authorization;

namespace Ramsha.Permissions.Domain.Services;

/// <summary>Non-caching store for domain-only hosts; shares the application's direct-state semantics.</summary>
public class PersistPermissionStore(IPermissionRepository assignmentRepository) : IPermissionStore, IPermissionStateStore
{
    /// <inheritdoc />
    public async Task<bool> IsAssignedAsync(string permissionName, string providerName, string providerKey)
        => await GetStateAsync(permissionName, providerName, providerKey) == PermissionStatus.Allow;

    /// <inheritdoc />
    public async Task<PermissionStatus> GetStateAsync(string permissionName, string providerName, string providerKey)
    {
        if (string.IsNullOrWhiteSpace(permissionName) || string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey))
        {
            return PermissionStatus.None;
        }

        var rows = await assignmentRepository.ReadOnlyListAsync(x =>
            x.Name == permissionName && x.ProviderName == providerName && x.ProviderKey == providerKey);
        return rows.Any(x => x.IsDenied)
            ? PermissionStatus.Deny
            : rows.Count > 0 ? PermissionStatus.Allow : PermissionStatus.None;
    }
}
