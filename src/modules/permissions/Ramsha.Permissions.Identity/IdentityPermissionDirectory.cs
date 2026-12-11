using Ramsha.Identity.Contracts;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Identity;

/// <summary>Projection adapter only. All user/role queries belong to Identity's shared directory.</summary>
public sealed class IdentityPermissionDirectory(IIdentityDirectory<Guid> directory) : IPermissionIdentityDirectory
{
    private static PermissionIdentityUser User(IdentityDirectoryUser<Guid> user) => new(user.Id, user.UserName, user.Email, user.IsLockedOut);
    private static PermissionIdentityRole Role(IdentityDirectoryRole<Guid> role) => new(role.Id, role.Name, role.IsBase);
    public async Task<PermissionIdentityUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken = default)
    { var user = await directory.FindUserAsync(userId, cancellationToken); return user is null ? null : User(user); }
    public async Task<IReadOnlyList<PermissionIdentityUser>> SearchUsersAsync(string? search, int take, CancellationToken cancellationToken = default)
        => (await directory.SearchUsersAsync(search, take, cancellationToken)).Select(User).ToArray();
    public async Task<IReadOnlyList<PermissionIdentityUser>> FindUsersByIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
        => (await directory.FindUsersByIdsAsync(userIds, cancellationToken)).Select(User).ToArray();
    public async Task<PermissionIdentityRole?> FindRoleByIdAsync(Guid roleId, CancellationToken cancellationToken = default)
    { var role = await directory.FindRoleByIdAsync(roleId, cancellationToken); return role is null ? null : Role(role); }
    public async Task<PermissionIdentityRole?> FindRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
    { var role = await directory.FindRoleByNameAsync(roleName, cancellationToken); return role is null ? null : Role(role); }
    public async Task<IReadOnlyList<PermissionIdentityRole>> SearchRolesAsync(string? search, int take, CancellationToken cancellationToken = default)
        => (await directory.SearchRolesAsync(search, take, cancellationToken)).Select(Role).ToArray();
    public async Task<IReadOnlyList<PermissionIdentityRole>> FindRolesByIdsAsync(IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default)
        => (await directory.FindRolesByIdsAsync(roleIds, cancellationToken)).Select(Role).ToArray();
}
