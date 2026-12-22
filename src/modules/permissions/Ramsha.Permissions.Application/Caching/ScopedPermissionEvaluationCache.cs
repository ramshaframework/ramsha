using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Per-request (scoped DI) memoization for user liveness, organization scope
/// membership, and scoped role name lookup. Avoids repeating membership and
/// role queries for every permission checked within a single HTTP request. Identity data is
/// resolved through <see cref="IUserFinder{TId}"/> and <see cref="IRoleFinder{TId}"/>; the scoped assignment reader filters active, unexpired memberships.
/// </summary>
public sealed class ScopedPermissionEvaluationCache(
    IUserFinder<Guid> userFinder,
    IRoleFinder<Guid> roleFinder,
    IScopedRoleAssignmentReader roleAssignments,
    IOrganizationScopeAccessValidator orgAccessValidator)
    : IScopedPermissionEvaluation, IPermissionEvaluationCacheInvalidator
{
    private readonly Dictionary<Guid, bool> _activeUsers = new();
    private readonly Dictionary<(Guid UserId, Guid CompanyId, Guid? BranchId), bool> _scopeAccess = new();
    private readonly Dictionary<(Guid UserId, Guid CompanyId), bool> _allBranchesAccess = new();
    private readonly Dictionary<(Guid UserId, Guid CompanyId, Guid? BranchId), IReadOnlyList<string>> _roleKeys = new();
    private readonly Dictionary<(Guid, Guid, Guid?), IReadOnlyList<string>> _companyRolesForBranch = new();

    /// <inheritdoc />
    public async Task<bool> IsActiveUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

        if (_activeUsers.TryGetValue(userId, out var cached))
        {
            return cached;
        }

        var user = await userFinder.FindAsync(userId, cancellationToken);
        var isActive = user is not null && !user.IsLockedOut;
        _activeUsers[userId] = isActive;
        return isActive;
    }

    /// <inheritdoc />
    public async Task<bool> HasScopeAccessAsync(
        Guid userId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
        {
            return false;
        }

        var key = (userId, companyId, branchId);
        if (_scopeAccess.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var allowed = await orgAccessValidator.HasScopeAccessAsync(userId, companyId, branchId, cancellationToken);
        _scopeAccess[key] = allowed;
        return allowed;
    }

    /// <inheritdoc />
    public async Task<bool> HasAllBranchesAccessAsync(
        Guid userId,
        Guid companyId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || companyId == Guid.Empty)
        {
            return false;
        }

        var key = (userId, companyId);
        if (_allBranchesAccess.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var allowed = await orgAccessValidator.HasAllBranchesAccessAsync(userId, companyId, cancellationToken);
        _allBranchesAccess[key] = allowed;
        return allowed;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetCompanyRoleNamesAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
        => GetRoleNamesAsync(userId, companyId, null, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetBranchRoleNamesAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken cancellationToken = default)
        => GetRoleNamesAsync(userId, companyId, branchId, cancellationToken);

    private async Task<IReadOnlyList<string>> GetRoleNamesAsync(
        Guid userId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userId == Guid.Empty || companyId == Guid.Empty || branchId == Guid.Empty)
        {
            return [];
        }

        var key = (userId, companyId, branchId);
        if (_roleKeys.TryGetValue(key, out var cached))
        {
            return cached;
        }

        if (!await IsActiveUserAsync(userId, cancellationToken))
        {
            _roleKeys[key] = [];
            return [];
        }

        // Verify user's organization membership and branch-to-company ownership BEFORE
        // resolving any scoped role assignments.
        if (branchId.HasValue
            ? !await HasScopeAccessAsync(userId, companyId, branchId, cancellationToken)
            : !await HasAllBranchesAccessAsync(userId, companyId, cancellationToken))
        {
            _roleKeys[key] = [];
            return [];
        }

        var roleIds = branchId.HasValue
            ? await roleAssignments.FindBranchRoleIdsAsync(userId, companyId, branchId.Value, cancellationToken)
            : await roleAssignments.FindCompanyRoleIdsAsync(userId, companyId, cancellationToken);
        var roles = await roleFinder.FindByIdsAsync(roleIds, cancellationToken);
        var rawNames = roles.Select(role => role.Name).ToArray();
        // Preserve exact RoleName casing (Ordinal) to stay compatible with stored R grants.
        IReadOnlyList<string> distinct = rawNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        _roleKeys[key] = distinct;
        return distinct;
    }

    /// <summary>Builds <c>RC</c> and <c>RCB</c> provider target tuples for the user's active scoped roles.</summary>
    public async Task<IReadOnlyList<(string ProviderName, string ProviderKey)>> GetScopedRoleTargetsAsync(
        Guid userId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var targets = new List<(string, string)>();
        var companyNames = branchId.HasValue
            ? await GetCompanyRolesForBranchAsync(userId, companyId, branchId.Value, cancellationToken)
            : await GetCompanyRoleNamesAsync(userId, companyId, cancellationToken);
        var names = branchId.HasValue
            ? companyNames.Concat(await GetBranchRoleNamesAsync(userId, companyId, branchId.Value, cancellationToken))
                .Distinct(StringComparer.Ordinal).ToArray()
            : companyNames.ToArray();
        targets.AddRange(names.Select(name => (PermissionProviderNames.RoleCompany, ScopedPermissionKey.BuildRoleCompany(name, companyId))));
        if (branchId.HasValue)
        {
            targets.AddRange(names.Select(name => (PermissionProviderNames.RoleCompanyBranch,
                ScopedPermissionKey.BuildRoleCompanyBranch(name, companyId, branchId.Value))));
        }

        return targets;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetCompanyRolesForBranchAsync(Guid userId, Guid companyId, Guid branchId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!await IsActiveUserAsync(userId, ct) || !await HasScopeAccessAsync(userId, companyId, branchId, ct))
        {
            return [];
        }

        // Separate key from company-wide evaluation, which requires AllBranches.
        var key = (userId, companyId, (Guid?)branchId);
        if (_companyRolesForBranch.TryGetValue(key, out var names))
        {
            return names;
        }

        var ids = await roleAssignments.FindCompanyRoleIdsAsync(userId, companyId, ct);
        names = (await roleFinder.FindByIdsAsync(ids, ct)).Where(x => !string.IsNullOrWhiteSpace(x.Name)).Select(x => x.Name!).Distinct(StringComparer.Ordinal).ToArray();
        _companyRolesForBranch[key] = names;
        return names;
    }

    /// <inheritdoc />
    public void Clear()
    {
        _activeUsers.Clear();
        _scopeAccess.Clear();
        _allBranchesAccess.Clear();
        _roleKeys.Clear();
        _companyRolesForBranch.Clear();
    }
}
