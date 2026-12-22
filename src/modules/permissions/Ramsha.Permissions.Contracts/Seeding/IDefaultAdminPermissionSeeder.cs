namespace Ramsha.Permissions.Contracts;

/// <summary>Explicit trusted installation operation. Never invoked automatically by Identity or workspace startup.</summary>
public interface IDefaultAdminPermissionSeeder
{
    /// <summary>Assigns all missing provider-compatible permissions to the specified administrator user and role.</summary>
    Task<DefaultAdminPermissionSeedResult> SeedAsync(
        Guid adminUserId,
        string adminRoleName,
        CancellationToken cancellationToken = default);
}
