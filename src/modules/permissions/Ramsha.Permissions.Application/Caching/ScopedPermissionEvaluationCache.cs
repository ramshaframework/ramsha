using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Permissions.Domain;
using Ramsha.Common.Domain;
namespace Ramsha.Permissions.Application;
/// <summary>
/// Per-request (scoped DI) memoization for user liveness, organization scope
/// membership, and scoped role name lookup. Avoids repeating membership and
/// role queries for every permission checked within a single HTTP request. Identity data is
/// resolved through <see cref="IUserFinder{TId}"/> and <see cref="IRoleFinder{TId}"/>; the role-assignment adapter owns scope semantics.
/// </summary>
public sealed class ScopedPermissionEvaluationCache(
    IUserFinder<Guid> userFinder, IRoleFinder<Guid> roleFinder,
    IPermissionRoleAssignments roleAssignments,
    IOrganizationScopeAccessValidator orgAccessValidator)
    : IPermissionEvaluationCacheInvalidator
{
    private readonly Dictionary<Guid, bool> _activeUsers = new();
    private readonly Dictionary<(Guid UserId, Guid CompanyId, Guid? BranchId), bool> _scopeAccess = new();
    private readonly Dictionary<(Guid UserId, Guid CompanyId), bool> _allBranchesAccess = new();
    private readonly Dictionary<(Guid UserId, Guid CompanyId, Guid? BranchId), IReadOnlyList<string>> _roleKeys = new();
    public async Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return false;
        if (_activeUsers.TryGetValue(userId, out var cached))
            return cached;
        var user = await userFinder.FindAsync(userId, cancellationToken);
        var isActive = user is not null && !user.IsLockedOut;
        _activeUsers[userId] = isActive;
        return isActive;
    }
    public async Task<bool> HasScopeAccessAsync(
        Guid userId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
            return false;

        var key = (userId, companyId, branchId);
        if (_scopeAccess.TryGetValue(key, out var cached))
            return cached;
        var allowed = await orgAccessValidator.HasScopeAccessAsync(userId, companyId, branchId, cancellationToken);
        _scopeAccess[key] = allowed;
        return allowed;
    }
    public async Task<bool> HasAllBranchesAccessAsync(
        Guid userId,
        Guid companyId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty)
            return false;
        var key = (userId, companyId);
        if (_allBranchesAccess.TryGetValue(key, out var cached))
            return cached;
        var allowed = await orgAccessValidator.HasAllBranchesAccessAsync(userId, companyId, cancellationToken);
        _allBranchesAccess[key] = allowed;
        return allowed;
    }
    public async Task<IReadOnlyList<string>> GetEffectiveRoleNamesAsync(
        Guid userId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
            return [];
        var key = (userId, companyId, branchId);
        if (_roleKeys.TryGetValue(key, out var cached))
            return cached;
        if (!await IsActiveUserAsync(userId, cancellationToken))
        {
            _roleKeys[key] = [];
            return [];
        }
        // Verify user's organization membership and branch-to-company ownership BEFORE
        // resolving any scoped role assignments.
        if (branchId.HasValue ? !await HasScopeAccessAsync(userId, companyId, branchId, cancellationToken)
            : !await HasAllBranchesAccessAsync(userId, companyId, cancellationToken))
        {
            _roleKeys[key] = [];
            return [];
        }
        // Scope semantics:
        // - Request with (companyId, null): ONLY company-wide assignments (BranchId == null).
        //   A single-branch role NEVER authorizes an all-branches/company-wide operation.
        // - Request with (companyId, branchId): company-wide (BranchId == null) AND exact branchId.
        var roleIds = await roleAssignments.FindEffectiveRoleIdsAsync(
            userId,
            companyId,
            branchId,
            cancellationToken);
        var roles = await roleFinder.FindByIdsAsync(roleIds, cancellationToken);
        var rawNames = roles.Select(role => role.Name).ToArray();
        // Preserve exact RoleName casing (Ordinal) to stay compatible with stored R grants.

        IReadOnlyList<string> distinct = rawNames
            .Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        _roleKeys[key] = distinct;
        return distinct;
    }
    public void Clear()
    {
        _activeUsers.Clear();
        _scopeAccess.Clear();
        _allBranchesAccess.Clear();
        _roleKeys.Clear();
    }
}
