using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.Identity.Domain;
using Ramsha.Organization.Domain;
using Ramsha.Permissions.Contracts;
namespace Ramsha.Permissions.Organization;
public sealed class IdentityPermissionDirectory<TUser, TRole>(IIdentityUserRepository<TUser, Guid> users,
    IIdentityRoleRepository<TRole, Guid> roles, IRepository<OrganizationRoleAssignment> assignments) : IPermissionIdentityDirectory
    where TUser : RamshaIdentityUserBase<Guid> where TRole : RamshaIdentityRoleBase<Guid>
{
    private static PermissionIdentityUser User(TUser u) => new(u.Id, u.UserName, u.Email, u.LockoutEnabled && u.LockoutEnd > DateTimeOffset.UtcNow);
    private static PermissionIdentityRole Role(TRole r) => new(r.Id, r.Name, r.IsBase);
    public async Task<PermissionIdentityUser?> FindUserAsync(Guid userId, CancellationToken cancellationToken = default)
    { var user = await users.ReadOnlyAsync(x => x.Id == userId, cancellationToken: cancellationToken); return user is null ? null : User(user); }
    public async Task<IReadOnlyList<PermissionIdentityUser>> SearchUsersAsync(string? search, int take, CancellationToken cancellationToken = default)
    {
        var query = (await users.GetQueryAsync()).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.UserName.Contains(search) || x.Email != null && x.Email.Contains(search));
        return (await query.OrderBy(x => x.UserName).ThenBy(x => x.Id).Take(Math.Clamp(take, 1, 200)).ToListAsync(cancellationToken)).Select(User).ToArray();
    }
    public async Task<IReadOnlyList<PermissionIdentityUser>> FindUsersByIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default)
        => (await users.ReadOnlyListAsync(x => userIds.Contains(x.Id), cancellationToken: cancellationToken)).Select(User).ToArray();
    public async Task<PermissionIdentityRole?> FindRoleByIdAsync(Guid roleId, CancellationToken cancellationToken = default)
    { var role = await roles.ReadOnlyAsync(x => x.Id == roleId, cancellationToken: cancellationToken); return role is null ? null : Role(role); }
    public async Task<PermissionIdentityRole?> FindRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
    { var role = await roles.ReadOnlyAsync(x => x.Name == roleName, cancellationToken: cancellationToken); return role is null || !string.Equals(role.Name, roleName, StringComparison.Ordinal) ? null : Role(role); }
    public async Task<IReadOnlyList<PermissionIdentityRole>> SearchRolesAsync(string? search, int take, CancellationToken cancellationToken = default)
    {
        var query = (await roles.GetQueryAsync()).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Name.Contains(search));
        return (await query.OrderBy(x => x.Name).ThenBy(x => x.Id).Take(Math.Clamp(take, 1, 200)).ToListAsync(cancellationToken)).Select(Role).ToArray();
    }
    public async Task<IReadOnlyList<PermissionIdentityRole>> FindRolesByIdsAsync(IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default)
        => (await roles.ReadOnlyListAsync(x => roleIds.Contains(x.Id), cancellationToken: cancellationToken)).Select(Role).ToArray();
    public async Task<IReadOnlyList<Guid>> FindEffectiveRoleIdsAsync(Guid userId, Guid companyId, Guid? branchId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        return (await assignments.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId && x.IsActive &&
            (x.ExpiresAtUtc == null || x.ExpiresAtUtc > now) && (branchId == null ? x.BranchId == null : x.BranchId == null || x.BranchId == branchId),
            cancellationToken: cancellationToken)).Select(x => x.RoleId).Distinct().ToArray();
    }
    public Task<bool> HasActiveRoleAssignmentAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        return assignments.AnyAsync(x => x.UserId == userId && x.RoleId == roleId && x.IsActive && (x.ExpiresAtUtc == null || x.ExpiresAtUtc > now), cancellationToken);
    }
}
