using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Permissions.Domain;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Ramsha;
using Ramsha.Authorization;

using Ramsha.Security.Claims;
using Ramsha.Common.Domain;
namespace Ramsha.Permissions.Application;
public sealed record ActorPermissionCapabilities(
    Guid ActorUserId,
    bool HasBootstrapClaim,
    bool HasManageGlobal,
    bool CanReadCatalog,
    IReadOnlyList<string> ManageableProviders);

/// <summary>
/// Resource-aware <see cref="IPermissionManagementAuthorizer"/> protecting BOTH
/// Ramsha's canonical <c>/api/permissions/*</c> endpoints and ERP workspace endpoints.
/// Enforces authentication, active actor/target state, company/branch ownership,
/// shared-role global authority, self-escalation prevention, and delegated grant ceilings.
/// </summary>
public sealed class WorkspacePermissionManagementAuthorizer(
    IPrincipalAccessor principalAccessor,
    IPermissionChecker permissionChecker,
    PermissionProviderResolversManager resolversManager,
    IPermissionRepository grants,
    IOptions<PermissionManagementOptions> options,
    IUserFinder<Guid> userFinder, IRoleFinder<Guid> roleFinder,
    IPermissionRoleAssignments roleAssignments,
    IRolePermissionKeyProvider globalRoleKeys,
    ICurrentOrganization currentOrganization,
    IOrganizationScopeAccessValidator orgAccessValidator,
    ScopedPermissionEvaluationCache evaluationCache,
    IPermissionBatchPreloader batchPreloader)
    : IPermissionManagementAuthorizer, IScopedRoleAssignmentAuthorizer
{
    public async Task AuthorizeAsync(
        PermissionManagementResource resource,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (actor, actorId) = await RequireAuthenticatedActiveActorAsync(cancellationToken);
        switch (resource.Operation)
        {
            case PermissionManagementOperation.ReadCatalog:
            {
                var capabilities = await EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken);
                if (!capabilities.CanReadCatalog)
                    throw Forbidden("You do not have permission to view the permission catalog.");
                return;
            }
            case PermissionManagementOperation.ReadAssignments:
                await AuthorizeTargetAsync(actor, actorId, resource.ProviderName, resource.ProviderKey, changes: null, isUpdate: false,
cancellationToken);
                return;
            case PermissionManagementOperation.UpdateAssignments:
                await AuthorizeTargetAsync(actor, actorId, resource.ProviderName, resource.ProviderKey, resource.Changes, isUpdate: true,
cancellationToken
    );
                return;
            default:
                throw Forbidden("Unsupported permission management operation.");
        }
    }
    public async Task<ScopedRoleAssignmentActor> GetCurrentActorAsync(
        CancellationToken cancellationToken = default)
    {
        var (actor, actorId) = await RequireAuthenticatedActiveActorAsync(cancellationToken);
        return new ScopedRoleAssignmentActor(actorId, PrincipalUserIdHelper.GetUserName(actor));
    }

    public async Task<ScopedRoleAssignmentCapabilities> EvaluateCapabilitiesAsync(
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequirePrincipalForActorAsync(actorUserId, cancellationToken);
        var capabilities = await EvaluateActorCapabilitiesAsync(actor, actorUserId, cancellationToken);
        return new ScopedRoleAssignmentCapabilities(capabilities.HasManageGlobal, capabilities.CanReadCatalog);
    }
    public async Task<bool> CanReadScopeAsync(
        Guid actorUserId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequirePrincipalForActorAsync(actorUserId, cancellationToken);
        return await CanReadScopeAsync(actor, actorUserId, companyId, branchId, cancellationToken);
    }
    public async Task AuthorizeWriteAsync(
        Guid actorUserId,
        Guid targetUserId,
        Guid roleId,
        string exactRoleName,
        Guid companyId,
        Guid? branchId,
        bool isActivatingOrCreating,
        CancellationToken cancellationToken = default)
    {
        var actor = await RequirePrincipalForActorAsync(actorUserId, cancellationToken);
        await AuthorizeRoleAssignmentWriteAsync(
            actor,
            actorUserId,
            targetUserId,
            roleId,
            exactRoleName,
            companyId,
            branchId,
            isActivatingOrCreating,
            cancellationToken);
    }
    private async Task<ClaimsPrincipal> RequirePrincipalForActorAsync(
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        var (actor, currentActorId) = await RequireAuthenticatedActiveActorAsync(cancellationToken);
        if (currentActorId != actorUserId)
            throw new RamshaErrorException(RamshaResultStatus.Unauthenticated, "Authentication is required.");
        return actor;
    }
    public async Task<(ClaimsPrincipal Actor, Guid ActorUserId)> RequireAuthenticatedActiveActorAsync(
        CancellationToken cancellationToken = default)
    {
        var actor = principalAccessor.Principal ?? new ClaimsPrincipal();
        if (!PrincipalUserIdHelper.TryGetAuthenticatedUserId(actor, out var actorId))
            throw new RamshaErrorException(RamshaResultStatus.Unauthenticated, "Authentication is required.");
        if (!await evaluationCache.IsActiveUserAsync(actorId, cancellationToken))
            throw Forbidden("Your account is inactive or locked.");
        return (actor, actorId);
    }
    public async Task<bool> HasGlobalManagementAsync(
        ClaimsPrincipal actor,

        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        // ManageGlobal is defined with provider ["U"] only, so scoped grants can never satisfy it.
        return await grants.AnyAsync(p => p.ProviderName == PermissionProviderNames.User && p.ProviderKey == ScopedPermissionKey.BuildUser(actorId) && p.Name == options.Value.ManageGlobalPermissionName, cancellationToken);
    }
    public async Task<ActorPermissionCapabilities> EvaluateActorCapabilitiesAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        var hasManageGlobal = await HasGlobalManagementAsync(actor, actorId, cancellationToken);
        var registeredProviders = resolversManager.PermissionResolvers
            .Select(r => r.GetProviderName())
            .ToHashSet(StringComparer.Ordinal);
        if (hasManageGlobal)
        {
            var all = PermissionProviderNames.StandardOrder
                .Where(registeredProviders.Contains)
                .Concat(registeredProviders.Where(p => !PermissionProviderNames.StandardOrder.Contains(p)))
                .ToArray();
            return new ActorPermissionCapabilities(actorId, false, true, true, all);
        }
        var canReadGlobal = await HasDirectGlobalReadAsync(actorId, cancellationToken);
        var canManageCompany = false;
        var canManageBranch = false;
        var canReadScoped = canReadGlobal;
        // Inspect currently accessible companies sequentially (never in parallel on one DbContext).
        var companies = await orgAccessValidator.GetAccessibleCompaniesAsync(actorId, cancellationToken);
        foreach (var company in companies)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hasAllBranches = await evaluationCache.HasAllBranchesAccessAsync(actorId, company.Id, cancellationToken);
            if (hasAllBranches)
            {
                if  (await  HasScopedPermissionAsync(actor,  actorId,  company.Id,  null,  options.Value.ManagePermissionName,
cancellationToken))
                {
                    canManageCompany = true;
                    canManageBranch = true;
                    canReadScoped = true;
                    break;
                }
                if (await HasScopedPermissionAsync(actor, actorId, company.Id, null, options.Value.ManageRoleAssignmentsPermissionName,
cancellationToken) ||
                    await  HasScopedPermissionAsync(actor,  actorId,  company.Id,  null,  options.Value.PermissionName,
cancellationToken))
                {
                    canReadScoped = true;
                }
            }

            if (!canManageBranch)
            {
                var branches = await orgAccessValidator.GetAccessibleBranchesAsync(actorId, company.Id, cancellationToken);
                foreach (var branch in branches)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (await HasScopedPermissionAsync(actor, actorId, company.Id, branch.Id, options.Value.ManagePermissionName,
cancellationToken)
    )
                    {
                        canManageBranch = true;
                        canReadScoped = true;
                        break;
                    }
                    if (!canReadScoped &&
                        (await  HasScopedPermissionAsync(actor,  actorId,  company.Id,  branch.Id,
options.Value.ManageRoleAssignmentsPermissionName, cancellationToken) ||
                         await HasScopedPermissionAsync(actor, actorId, company.Id, branch.Id, options.Value.PermissionName,
cancellationToken)))
                    {
                        canReadScoped = true;
                    }
                }
            }
        }
        var providers = new List<string>();
        if (canManageCompany && registeredProviders.Contains(PermissionProviderNames.UserCompany))
            providers.Add(PermissionProviderNames.UserCompany);
        if (canManageCompany && registeredProviders.Contains(PermissionProviderNames.RoleCompany)) providers.Add(PermissionProviderNames.RoleCompany);
        if (canManageBranch && registeredProviders.Contains(PermissionProviderNames.RoleCompanyBranch)) providers.Add(PermissionProviderNames.RoleCompanyBranch);
        if (canManageBranch && registeredProviders.Contains(PermissionProviderNames.UserCompanyBranch))
            providers.Add(PermissionProviderNames.UserCompanyBranch);
        return new ActorPermissionCapabilities(
            actorId,
            false,
            HasManageGlobal: false,
            CanReadCatalog: canReadScoped,
            ManageableProviders: providers);
    }
    public async Task<bool> CanReadScopeAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        if (await HasGlobalManagementAsync(actor, actorId, cancellationToken))
            return true;
        var allowedMembership = branchId is null
            ? await evaluationCache.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken)
            : await evaluationCache.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken);
        if (!allowedMembership)
            return false;
        return  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  options.Value.PermissionName,
cancellationToken)
            ||  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  options.Value.ManagePermissionName,
cancellationToken)
            || await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.ManageRoleAssignmentsPermissionName,
cancellationToken);
    }

    public async Task<bool> CanUpdateScopeAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        if (await HasGlobalManagementAsync(actor, actorId, cancellationToken))
            return true;
        var allowedMembership = branchId is null
            ? await evaluationCache.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken)
            : await evaluationCache.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken);
        if (!allowedMembership)
            return false;
        return  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  options.Value.ManagePermissionName,
cancellationToken);
    }
    public async Task AuthorizeRoleAssignmentWriteAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid targetUserId,
        Guid roleId,
        string exactRoleName,
        Guid companyId,
        Guid? branchId,
        bool isActivatingOrCreating,
        CancellationToken cancellationToken = default)
    {
        var hasManageGlobal = await HasGlobalManagementAsync(actor, actorId, cancellationToken);
        if (!hasManageGlobal)
        {
            var allowedMembership = branchId is null
                ? await evaluationCache.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken)
                : await evaluationCache.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken);
            if (!allowedMembership)
                throw Forbidden("You do not have organization scope access to manage role assignments here.");
            var canAssign =
                await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.ManageRoleAssignmentsPermissionName,
cancellationToken)
                ||  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  options.Value.ManagePermissionName,
cancellationToken);
            if (!canAssign)
                throw Forbidden("You do not have permission to manage scoped role assignments in this scope.");
        }
        if (isActivatingOrCreating && targetUserId == actorId)
            throw Forbidden("You cannot assign or activate a role for your own account.");
        // Prevent a delegated manager from bypassing the UC/UCB delegation ceiling by
        // assigning a role that carries permissions they do not effectively hold in this scope.
        if (isActivatingOrCreating && !hasManageGlobal)
        {
            var roleProvider = branchId.HasValue ? PermissionProviderNames.RoleCompanyBranch : PermissionProviderNames.RoleCompany;
            var roleKey = branchId.HasValue ? ScopedPermissionKey.BuildRoleCompanyBranch(exactRoleName, companyId, branchId.Value)
                : ScopedPermissionKey.BuildRoleCompany(exactRoleName, companyId);
            var rolePermissions = (await grants.ReadOnlyListAsync(
                p => p.ProviderName == roleProvider && p.ProviderKey == roleKey,
                cancellationToken: cancellationToken)).Select(p => p.Name).Distinct(StringComparer.Ordinal).ToArray();
            await EnsureActorHoldsAllPermissionsInScopeAsync(
                actor,
                actorId,
                companyId,
                branchId,
                rolePermissions,
                cancellationToken);
        }
    }
    private async Task AuthorizeTargetAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        string? providerName,
        string? providerKey,
        IReadOnlyList<PermissionInput>? changes,
        bool isUpdate,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey))
            throw Invalid("Provider name and provider key are required.");
        if (!resolversManager.PermissionResolvers.Any(r => string.Equals(r.GetProviderName(), providerName, StringComparison.Ordinal)))
            throw Invalid($"Unknown permission provider: {providerName}");
        var hasManageGlobal = await HasGlobalManagementAsync(actor, actorId, cancellationToken);
        var enablingNames = isUpdate && changes is not null
            ? changes.Where(c => c is not null && c.IsEnabled && !string.IsNullOrWhiteSpace(c.Name))
                .Select(c => c.Name)
                .Distinct(StringComparer.Ordinal)
                .ToArray()
            : [];
        switch (providerName)
        {
            case PermissionProviderNames.User:
            {
                if (!ScopedPermissionKey.TryParseUser(providerKey, out var targetUserId))
                    throw Invalid("Invalid user provider key. Expected a valid non-empty user GUID.");
                var user = await userFinder.FindAsync(targetUserId, cancellationToken);
                if (user is null)
                    throw NotFound("Target user was not found.");
                if (isUpdate)
                {
                    if (!hasManageGlobal)
                        throw Forbidden("Global user (U) direct grants require global permission management authority.");
                    if (targetUserId == actorId && enablingNames.Length > 0)
                        throw Forbidden("Self-escalation is not allowed: you cannot grant global permissions to yourself.");
                    if (user.IsLockedOut && enablingNames.Length > 0)
                        throw Invalid("Cannot add new grants to a locked user. Existing grants may still be revoked.");
                }
                else
                {
                    if (!hasManageGlobal && !await HasDirectGlobalReadAsync(actorId, cancellationToken))
                        throw Forbidden("You do not have permission to read global user (U) grants.");
                }
                return;
            }

            case PermissionProviderNames.Role:
            {
                // Preserve exact stored RoleName match (never change casing/normalization).
                var role = await roleFinder.FindByNameAsync(providerKey, cancellationToken);
                if (role is null || !string.Equals(role.Name, providerKey, StringComparison.Ordinal))
                    throw NotFound($"Role '{providerKey}' was not found.");
                // Roles in the current ERP model are shared across companies; a screen
                // company filter does not localize modifying R grants.
                if (isUpdate)
                {
                    if (!hasManageGlobal)
                        throw Forbidden("Shared role (R) permission grants require global permission management authority.");
                    if (enablingNames.Length > 0)
                    {
                        var actorHoldsRole = await roleAssignments.HasActiveRoleAssignmentAsync(
                            actorId,
                            role.Id,
                            cancellationToken);
                        if (actorHoldsRole)
                        {
                            // Shared R grants can affect global memberships. A permission held only in
                            // the current scope cannot be used to promote one's own role globally.
                            using var globalScope = currentOrganization.Change(null, null);
                            await batchPreloader.PreloadAsync(
                                [(PermissionProviderNames.User, ScopedPermissionKey.BuildUser(actorId))],
                                cancellationToken);
                            foreach (var name in enablingNames)
                            {
                                if (!await permissionChecker.IsAssignedAsync(actor, name))
                                    throw Forbidden($"Cannot grant '{name}' to a role currently assigned to your own account without holding it globally.")
    ;
                            }
                        }
                    }
                }
                else
                {
                    if (!hasManageGlobal && !await HasDirectGlobalReadAsync(actorId, cancellationToken))
                        throw Forbidden("You do not have permission to read shared role (R) grants.");
                }
                return;
            }
            case PermissionProviderNames.RoleCompany:
            case PermissionProviderNames.RoleCompanyBranch:
            {
                string roleName; Guid companyId; Guid? branchId = null;
                if (providerName == PermissionProviderNames.RoleCompany)
                {
                    if (!ScopedPermissionKey.TryParseRoleCompany(providerKey, out roleName, out companyId)) throw Invalid("Invalid RC key.");
                }
                else
                {
                    if (!ScopedPermissionKey.TryParseRoleCompanyBranch(providerKey, out roleName, out companyId, out var branch)) throw Invalid("Invalid RCB key.");
                    branchId = branch;
                }
                var role = await roleFinder.FindByNameAsync(roleName, cancellationToken) ?? throw NotFound("Role was not found.");
                if (await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken) is not { IsActive: true }) throw NotFound("Company is inactive or missing.");
                if (branchId.HasValue && await orgAccessValidator.GetBranchAsync(companyId, branchId.Value, cancellationToken) is not { IsActive: true }) throw NotFound("Invalid branch ownership or inactive branch.");
                if (!isUpdate)
                {
                    if (!await CanReadScopeAsync(actor, actorId, companyId, branchId, cancellationToken)) throw Forbidden("Cannot read this scope.");
                    return;
                }
                if (!await CanUpdateScopeAsync(actor, actorId, companyId, branchId, cancellationToken)) throw Forbidden("Cannot manage this scope.");
                if (enablingNames.Length == 0) return;
                var actorRoles = branchId.HasValue
                    ? await roleAssignments.FindBranchRoleIdsAsync(actorId, companyId, branchId.Value, cancellationToken)
                    : await roleAssignments.FindCompanyRoleIdsAsync(actorId, companyId, cancellationToken);
                if (actorRoles.Contains(role.Id)) throw Forbidden("Cannot add permissions to your own scoped role access.");
                if (!hasManageGlobal) await EnsureActorHoldsAllPermissionsInScopeAsync(actor, actorId, companyId, branchId, enablingNames, cancellationToken);
                return;
            }
            case PermissionProviderNames.UserCompany:
            {
                if (!ScopedPermissionKey.TryParseUserCompany(providerKey, out var targetUserId, out var companyId))
                    throw Invalid("Invalid UC provider key format. Resolve the target through the server.");
                await AuthorizeScopedTargetAsync(actor, actorId, targetUserId, companyId, null,
                    isUpdate, enablingNames, hasManageGlobal, cancellationToken);
                return;
            }
            case PermissionProviderNames.UserCompanyBranch:
            {
                if (!ScopedPermissionKey.TryParseUserCompanyBranch(providerKey, out var targetUserId, out var companyId, out var branchId))
                    throw Invalid("Invalid UCB provider key format. Resolve the target through the server.");
                await AuthorizeScopedTargetAsync(actor, actorId, targetUserId, companyId, branchId,
                    isUpdate, enablingNames, hasManageGlobal, cancellationToken);
                return;
            }
            default:
                // Any future custom provider requires explicit global management authority until scoped rules are added.
                if (!hasManageGlobal)
                    throw Forbidden($"Managing provider '{providerName}' requires global permission management authority.");
                return;
        }
    }
    private async Task AuthorizeScopedTargetAsync(
        ClaimsPrincipal actor, Guid actorId, Guid targetUserId, Guid companyId, Guid? branchId,
        bool isUpdate, IReadOnlyCollection<string> enablingNames, bool hasManageGlobal, CancellationToken cancellationToken)
    {
        var user = await userFinder.FindAsync(targetUserId, cancellationToken)
            ?? throw NotFound("Target user was not found.");
        var company = await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken);
        if (company is null || !company.IsActive)
            throw NotFound("Target company was not found or is inactive.");
        if (branchId.HasValue)
        {
            var branch = await orgAccessValidator.GetBranchAsync(companyId, branchId.Value, cancellationToken);
            if (branch is null || !branch.IsActive)
                throw NotFound("Target branch was not found, is inactive, or does not belong to the specified company.");
        }
        if (!isUpdate)
        {
            if (!await CanReadScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
                throw Forbidden("You do not have permission to read grants in this scope.");
            return;
        }
        // Branchless management still requires AllBranches, not mere company membership.
        if (!await CanUpdateScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
            throw Forbidden("You do not have permission management access in this scope.");
        // Revoking stale grants does not require a currently active target membership.
        if (enablingNames.Count == 0) return;
        if (user.IsLockedOut)
            throw Invalid("Cannot add new grants to a locked user. Existing grants may still be revoked.");
        if (!await evaluationCache.HasScopeAccessAsync(targetUserId, companyId, branchId, cancellationToken))
            throw Invalid("Target user does not have access to this scope. Existing grants may still be revoked.");
        if (targetUserId == actorId)
            throw Forbidden("Self-escalation is not allowed: you cannot grant scoped permissions to yourself.");
        if (!hasManageGlobal)
            await EnsureActorHoldsAllPermissionsInScopeAsync(actor, actorId, companyId, branchId, enablingNames, cancellationToken);
    }

    private async Task<bool> HasDirectGlobalReadAsync(
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var key = ScopedPermissionKey.BuildUser(actorId);
        return await grants.AnyAsync(p => p.ProviderName == "U" && p.ProviderKey == key &&
            (p.Name == options.Value.PermissionName || p.Name == options.Value.ManagePermissionName), cancellationToken);
    }
    private async Task<bool> HasScopedPermissionAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        string permissionName,
        CancellationToken cancellationToken)
    {
        using var _ = currentOrganization.Change(companyId, branchId);
        await PreloadActorTargetsInScopeAsync(actor, actorId, companyId, branchId, cancellationToken);
        return await permissionChecker.IsAssignedAsync(actor, permissionName);
    }
    private async Task EnsureActorHoldsAllPermissionsInScopeAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        IReadOnlyCollection<string> permissionNames,
        CancellationToken cancellationToken)
    {
        if (permissionNames.Count == 0)
            return;
        foreach (var permission in permissionNames)
        {
            if (permission == options.Value.ManageGlobalPermissionName || options.Value.GlobalOnlyPermissions.Contains(permission))
                throw Forbidden($"Permission '{permission}' can only be delegated by a global permission administrator.");
        }
        using var _ = currentOrganization.Change(companyId, branchId);
        await PreloadActorTargetsInScopeAsync(actor, actorId, companyId, branchId, cancellationToken);
        foreach (var permission in permissionNames)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!await permissionChecker.IsAssignedAsync(actor, permission))
                throw Forbidden($"Delegation limit exceeded: you cannot grant '{permission}' because you do not hold it in this target scope.");
        }
    }
    private async Task PreloadActorTargetsInScopeAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var roleTargets = await evaluationCache.GetScopedRoleTargetsAsync(actorId, companyId, branchId, cancellationToken);
        var targets = new List<(string ProviderName, string ProviderKey)>
        {
            (PermissionProviderNames.User, ScopedPermissionKey.BuildUser(actorId)),
            (PermissionProviderNames.UserCompany, ScopedPermissionKey.BuildUserCompany(actorId, companyId))
        };
        if (branchId.HasValue)
            targets.Add((PermissionProviderNames.UserCompanyBranch,  ScopedPermissionKey.BuildUserCompanyBranch(actorId,  companyId,
branchId.Value)));
        targets.AddRange(roleTargets);
        foreach (var roleName in (await globalRoleKeys.GetRoleKeysAsync(actor)).Distinct(StringComparer.Ordinal))
            targets.Add((PermissionProviderNames.Role, roleName));
        await batchPreloader.PreloadAsync(targets, cancellationToken);
    }
    private static RamshaErrorException Forbidden(string message)
        => new(RamshaResultStatus.Forbidden, message);
    private static RamshaErrorException Invalid(string message)
        => new(RamshaResultStatus.Invalid, message);
    private static RamshaErrorException NotFound(string message)
        => new(RamshaResultStatus.NotFound, message);
}
