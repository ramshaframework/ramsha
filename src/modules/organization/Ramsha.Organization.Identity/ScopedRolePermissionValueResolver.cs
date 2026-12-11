using Ramsha.Authorization;

namespace Ramsha.Organization.Identity;

/// <summary>Additional scoped membership source for the same R + exact RoleName grants.
/// Global RolePermissionValueResolver remains active in every organization scope.</summary>
public sealed class ScopedRolePermissionValueResolver(IPermissionStore store, IScopedRolePermissionKeyProvider roleKeys)
    : PermissionValueResolver("R")
{
    public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        if (context.Principal?.Identities.Any(i => i.IsAuthenticated) != true)
            return PermissionStatus.None;

        var keys = await roleKeys.GetRoleKeysAsync(context.Principal);
        foreach (var key in keys.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.Ordinal))
            if (await store.IsAssignedAsync(context.Permission.Name, "R", key))
                return PermissionStatus.Allow;
        return PermissionStatus.None;
    }
}
