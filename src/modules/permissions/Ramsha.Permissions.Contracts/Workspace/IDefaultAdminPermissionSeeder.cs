namespace Ramsha.Permissions.Contracts;
/// <summary>Counts newly created permission grants while seeding the default admin.</summary>
public sealed record DefaultAdminPermissionSeedResult(int UserPermissionsAdded, int RolePermissionsAdded);
/// <summary>
/// Permissions-owned bootstrap operation invoked by Identity after it creates the default admin
/// user and role. The permission catalog, grant persistence, and idempotency remain in Permissions.
/// </summary>
public interface IDefaultAdminPermissionSeeder
{
    Task<DefaultAdminPermissionSeedResult> SeedAsync(
        Guid adminUserId,
        string adminRoleName,
        CancellationToken cancellationToken = default);
}
