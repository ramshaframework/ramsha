namespace Ramsha.Permissions.Contracts;

/// <summary>Explicit trusted installation operation. Never invoked automatically by Identity or workspace startup.</summary>
public interface IDefaultAdminPermissionSeeder
{
    Task<DefaultAdminPermissionSeedResult> SeedAsync(
        Guid adminUserId,
        string adminRoleName,
        CancellationToken cancellationToken = default);
}
