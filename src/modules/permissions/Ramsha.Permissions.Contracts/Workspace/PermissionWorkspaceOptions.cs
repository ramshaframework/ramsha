namespace Ramsha.Permissions.Contracts;
/// <summary>Explicit opt-in. No accounts, secrets, grants or migrations are bootstrapped.</summary>
public sealed class PermissionWorkspaceOptions
{
    public bool Enabled { get; set; }
    public bool OrganizationScopes { get; set; }
    public HashSet<string> GlobalOnlyPermissions { get; } = new(StringComparer.Ordinal)
    {
        PermissionWorkspacePermissions.Permissions.ManageGlobal,
        PermissionWorkspacePermissions.Users, PermissionWorkspacePermissions.Roles,
        "organization:access:manageGlobal", "translations:manage"
    };
}
public interface IPermissionRevisionReader
{
    Task<string> GetRevisionAsync(Guid userId, Guid? companyId, CancellationToken cancellationToken = default);
}
