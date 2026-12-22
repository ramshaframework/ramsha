using Ramsha.Authorization;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Explicit installation helper assigning missing declared permissions to an administrator user and role.
/// </summary>
public sealed class DefaultAdminPermissionSeeder(
    IPermissionDefinitionManager definitions,
    IPermissionManager manager) : IDefaultAdminPermissionSeeder
{
    /// <inheritdoc />
    public async Task<DefaultAdminPermissionSeedResult> SeedAsync(
        Guid adminUserId,
        string adminRoleName,
        CancellationToken cancellationToken = default)
    {
        var userKey = ScopedPermissionKey.BuildUser(adminUserId);
        var roleKey = ScopedPermissionKey.BuildRole(adminRoleName);
        var all = await definitions.GetPermissionsAsync();

        async Task<int> Seed(string provider, string key)
        {
            var existing = (await manager.GetAllAsync(provider, key)).Where(p => p.IsAssigned).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var missing = all.Where(d => (d.Providers.Count == 0 || d.Providers.Contains(provider)) && !existing.Contains(d.Name))
                .Select(d => new PermissionInput(d.Name, true)).ToArray();
            foreach (var batch in missing.Chunk(1000))
            {
                var result = await manager.UpdateAsync(provider, key, batch, cancellationToken);
                if (!result.Succeeded)
                {
                    throw new RamshaErrorException(result.Status).WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.PermissionBootstrapFailed);
                }
            }

            return missing.Length;
        }

        return new(await Seed("U", userKey), await Seed("R", roleKey));
    }
}
