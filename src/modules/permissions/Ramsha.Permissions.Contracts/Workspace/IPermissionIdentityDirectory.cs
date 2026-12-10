namespace Ramsha.Permissions.Contracts;
/// <summary>
/// Identity read port consumed by Permissions for user/role lookup and effective scoped-role
/// assignment checks. Optional adapters supply Identity data and delegate Organization-owned assignment queries.
/// </summary>
public interface IPermissionIdentityDirectory
{
    Task<PermissionIdentityUser?> FindUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityUser>> SearchUsersAsync(
        string? search,
        int take,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityUser>> FindUsersByIdsAsync(

        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
    Task<PermissionIdentityRole?> FindRoleByIdAsync(
        Guid roleId,
        CancellationToken cancellationToken = default);
    Task<PermissionIdentityRole?> FindRoleByNameAsync(
        string roleName,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityRole>> SearchRolesAsync(
        string? search,
        int take,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionIdentityRole>> FindRolesByIdsAsync(
        IReadOnlyCollection<Guid> roleIds,
        CancellationToken cancellationToken = default);
    /// <summary>
    /// Returns role IDs from active, unexpired assignments that cover the requested company/branch.
    /// Organization owns these assignment rows; its adapter supplies their live scope semantics.
    /// </summary>
    Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(
        Guid userId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default);
    /// <summary>True if the user currently holds the role in any active, unexpired scope.</summary>
    Task<bool> HasActiveRoleAssignmentAsync(
        Guid userId,
        Guid roleId,
        CancellationToken cancellationToken = default);
}
/// <summary>Identity user fields required for permission decisions and target display.</summary>
public sealed record PermissionIdentityUser(
    Guid Id,
    string? UserName,
    string? Email,
    bool IsLockedOut);
/// <summary>Identity role fields required for permission decisions and target display.</summary>
public sealed record PermissionIdentityRole(
    Guid Id,
    string? Name,
    bool IsBase);
