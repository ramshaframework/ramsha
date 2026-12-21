namespace Ramsha.Authorization;

/// <summary>
/// Permission value resolver that evaluates global role grants (provider name <c>R</c>).
/// </summary>
/// <param name="store">The persisted permission store.</param>
/// <param name="roleKeys">Provider extracting role lookup keys from the authenticated principal.</param>
public sealed class RolePermissionValueResolver(
    IPermissionStore store,
    IRolePermissionKeyProvider roleKeys) : PermissionValueResolver("R")
{
    /// <inheritdoc />
    public override async Task<PermissionStatus> ResolveAsync(PermissionResolveContext context)
    {
        if (context.Principal?.Identities.Any(i => i.IsAuthenticated) != true)
        {
            return PermissionStatus.None;
        }

        var keys = await roleKeys.GetRoleKeysAsync(context.Principal);
        foreach (var key in keys.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.Ordinal))
        {
            if (await store.IsAssignedAsync(context.Permission.Name, "R", key))
            {
                return PermissionStatus.Allow;
            }
        }

        return PermissionStatus.None;
    }
}
