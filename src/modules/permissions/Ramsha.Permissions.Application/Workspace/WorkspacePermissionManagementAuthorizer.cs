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
    IOptions<PermissionWorkspaceOptions> options,
    IPermissionIdentityDirectory identityDirectory,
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
        if (PrincipalUserIdHelper.HasBootstrapManagementClaim(actor))
            return true;
        await batchPreloader.PreloadAsync(
            [(PermissionProviderNames.User, ScopedPermissionKey.BuildUser(actorId))],
            cancellationToken);
        // ManageGlobal is defined with provider ["U"] only, so scoped grants can never satisfy it.
        return (await grants.ReadOnlyListAsync(p => p.ProviderName == "U" && p.ProviderKey == ScopedPermissionKey.BuildUser(actorId) && p.Name == PermissionWorkspacePermissions.Permissions.ManageGlobal, cancellationToken: cancellationToken)).Count > 0;
    }
    public async Task<ActorPermissionCapabilities> EvaluateActorCapabilitiesAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        var hasBootstrap = PrincipalUserIdHelper.HasBootstrapManagementClaim(actor);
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
            return new ActorPermissionCapabilities(actorId, hasBootstrap, true, true, all);
        }
        var canReadGlobal = await HasDirectGlobalReadAsync(actor, actorId, cancellationToken);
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
                if  (await  HasScopedPermissionAsync(actor,  actorId,  company.Id,  null,  PermissionWorkspacePermissions.Permissions.Manage,
cancellationToken))
                {
                    canManageCompany = true;
                    canManageBranch = true;
                    canReadScoped = true;
                    break;
                }
                if (await HasScopedPermissionAsync(actor, actorId, company.Id, null, PermissionWorkspacePermissions.Permissions.ManageRoleAssignments,
cancellationToken) ||
                    await  HasScopedPermissionAsync(actor,  actorId,  company.Id,  null,  PermissionWorkspacePermissions.Permissions.Default,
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
                    if (await HasScopedPermissionAsync(actor, actorId, company.Id, branch.Id, PermissionWorkspacePermissions.Permissions.Manage,
cancellationToken)
    )
                    {
                        canManageBranch = true;
                        canReadScoped = true;
                        break;
                    }
                    if (!canReadScoped &&
                        (await  HasScopedPermissionAsync(actor,  actorId,  company.Id,  branch.Id,
PermissionWorkspacePermissions.Permissions.ManageRoleAssignments, cancellationToken) ||
                         await HasScopedPermissionAsync(actor, actorId, company.Id, branch.Id, PermissionWorkspacePermissions.Permissions.Default,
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
        if (canManageBranch && registeredProviders.Contains(PermissionProviderNames.UserCompanyBranch))
            providers.Add(PermissionProviderNames.UserCompanyBranch);
        return new ActorPermissionCapabilities(
            actorId,
            hasBootstrap,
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
        return  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  PermissionWorkspacePermissions.Permissions.Default,
cancellationToken)
            ||  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  PermissionWorkspacePermissions.Permissions.Manage,
cancellationToken)
            || await HasScopedPermissionAsync(actor, actorId, companyId, branchId, PermissionWorkspacePermissions.Permissions.ManageRoleAssignments,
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
        return  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  PermissionWorkspacePermissions.Permissions.Manage,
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
        var hasBootstrap = PrincipalUserIdHelper.HasBootstrapManagementClaim(actor);
        if (!hasManageGlobal)
        {
            var allowedMembership = branchId is null
                ? await evaluationCache.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken)
                : await evaluationCache.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken);
            if (!allowedMembership)
                throw Forbidden("You do not have organization scope access to manage role assignments here.");
            var canAssign =
                await HasScopedPermissionAsync(actor, actorId, companyId, branchId, PermissionWorkspacePermissions.Permissions.ManageRoleAssignments,
cancellationToken)
                ||  await  HasScopedPermissionAsync(actor,  actorId,  companyId,  branchId,  PermissionWorkspacePermissions.Permissions.Manage,
cancellationToken);
            if (!canAssign)
                throw Forbidden("You do not have permission to manage scoped role assignments in this scope.");
        }
        if (isActivatingOrCreating && targetUserId == actorId && !hasBootstrap)
            throw Forbidden("You cannot assign or activate a role for your own account.");
        // Prevent a delegated manager from bypassing the UC/UCB delegation ceiling by
        // assigning a role that carries permissions they do not effectively hold in this scope.
        if (isActivatingOrCreating && !hasManageGlobal)
        {
            var rolePermissions = (await grants.ReadOnlyListAsync(
                p => p.ProviderName == PermissionProviderNames.Role && p.ProviderKey == exactRoleName,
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
        var hasBootstrap = PrincipalUserIdHelper.HasBootstrapManagementClaim(actor);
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
                var user = await identityDirectory.FindUserAsync(targetUserId, cancellationToken);
                if (user is null)
                    throw NotFound("Target user was not found.");
                if (isUpdate)
                {
                    if (!hasManageGlobal)
                        throw Forbidden("Global user (U) direct grants require global permission management authority.");
                    if (targetUserId == actorId && enablingNames.Length > 0 && !hasBootstrap)
                        throw Forbidden("Self-escalation is not allowed: you cannot grant global permissions to yourself.");
                    if (user.IsLockedOut && enablingNames.Length > 0)
                        throw Invalid("Cannot add new grants to a locked user. Existing grants may still be revoked.");
                }
                else
                {
                    if (!hasManageGlobal && !await HasDirectGlobalReadAsync(actor, actorId, cancellationToken))
                        throw Forbidden("You do not have permission to read global user (U) grants.");
                }
                return;
            }

            case PermissionProviderNames.Role:
            {
                // Preserve exact stored RoleName match (never change casing/normalization).
                var role = await identityDirectory.FindRoleByNameAsync(providerKey, cancellationToken);
                if (role is null || !string.Equals(role.Name, providerKey, StringComparison.Ordinal))
                    throw NotFound($"Role '{providerKey}' was not found.");
                // Roles in the current ERP model are shared across companies; a screen
                // company filter does not localize modifying R grants.
                if (isUpdate)
                {
                    if (!hasManageGlobal)
                        throw Forbidden("Shared role (R) permission grants require global permission management authority.");
                    if (enablingNames.Length > 0 && !hasBootstrap)
                    {
                        var actorHoldsRole = await identityDirectory.HasActiveRoleAssignmentAsync(
                            actorId,
                            role.Id,
                            cancellationToken);
                        if (actorHoldsRole)
                        {
                            // Prevent indirect self-escalation by granting unheld permissions to a role assigned to oneself.
                            await batchPreloader.PreloadAsync(
                                [(PermissionProviderNames.User, ScopedPermissionKey.BuildUser(actorId))],
                                cancellationToken);
                            foreach (var name in enablingNames)
                            {
                                if (!await permissionChecker.IsAssignedAsync(actor, name))
                                    throw Forbidden($"Cannot grant '{name}' to a role currently assigned to your own account without holding it directly.")
    ;
                            }
                        }
                    }
                }
                else
                {
                    if (!hasManageGlobal && !await HasDirectGlobalReadAsync(actor, actorId, cancellationToken))
                        throw Forbidden("You do not have permission to read shared role (R) grants.");
                }
                return;
            }
            case PermissionProviderNames.UserCompany:
            {
                if (!ScopedPermissionKey.TryParseUserCompany(providerKey, out var targetUserId, out var companyId))
                    throw Invalid("Invalid UC provider key format. Resolve the target through the server.");
                var user = await identityDirectory.FindUserAsync(targetUserId, cancellationToken);
                if (user is null)
                    throw NotFound("Target user was not found.");
                var company = await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken);
                if (company is null || !company.IsActive)
                    throw NotFound("Target company was not found or is inactive.");
                if (isUpdate)
                {
                    if (!await CanUpdateScopeAsync(actor, actorId, companyId, null, cancellationToken))
                        throw Forbidden("You do not have all-branches company permission management access for this company.");

                    if (enablingNames.Length > 0)
                    {
                        if (user.IsLockedOut)
                            throw Invalid("Cannot add new grants to a locked user. Existing grants may still be revoked.");
                        if (!await evaluationCache.HasScopeAccessAsync(targetUserId, companyId, null, cancellationToken))
                            throw Invalid("Target user is not a member of the specified company. Existing grants may still be revoked.");
                        if (targetUserId == actorId && !hasBootstrap)
                            throw Forbidden("Self-escalation is not allowed: you cannot grant company permissions to yourself.");
                        if (!hasManageGlobal)
                        {
                            await EnsureActorHoldsAllPermissionsInScopeAsync(
                                actor, actorId, companyId, null, enablingNames, cancellationToken);
                        }
                    }
                }
                else
                {
                    if (!await CanReadScopeAsync(actor, actorId, companyId, null, cancellationToken))
                        throw Forbidden("You do not have permission to read UC grants for this company.");
                }
                return;
            }
            case PermissionProviderNames.UserCompanyBranch:
            {
                if (!ScopedPermissionKey.TryParseUserCompanyBranch(providerKey, out var targetUserId, out var companyId, out var branchId))
                    throw Invalid("Invalid UCB provider key format. Resolve the target through the server.");
                var user = await identityDirectory.FindUserAsync(targetUserId, cancellationToken);
                if (user is null)
                    throw NotFound("Target user was not found.");
                var company = await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken);
                if (company is null || !company.IsActive)
                    throw NotFound("Target company was not found or is inactive.");
                var branch = await orgAccessValidator.GetBranchAsync(companyId, branchId, cancellationToken);
                if (branch is null || !branch.IsActive)
                    throw NotFound("Target branch was not found, is inactive, or does not belong to the specified company.");
                if (isUpdate)
                {
                    if (!await CanUpdateScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
                        throw Forbidden("You do not have branch permission management access for this branch.");
                    if (enablingNames.Length > 0)
                    {
                        if (user.IsLockedOut)
                            throw Invalid("Cannot add new grants to a locked user. Existing grants may still be revoked.");
                        if (!await evaluationCache.HasScopeAccessAsync(targetUserId, companyId, branchId, cancellationToken))
                            throw Invalid("Target user does not have access to the specified branch. Existing grants may still be revoked.");
                        if (targetUserId == actorId && !hasBootstrap)
                            throw Forbidden("Self-escalation is not allowed: you cannot grant branch permissions to yourself.");
                        if (!hasManageGlobal)
                        {
                            await EnsureActorHoldsAllPermissionsInScopeAsync(
                                actor, actorId, companyId, branchId, enablingNames, cancellationToken);
                        }
                    }

                }
                else
                {
                    if (!await CanReadScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
                        throw Forbidden("You do not have permission to read UCB grants for this branch.");
                }
                return;
            }
            default:
                // Any future custom provider requires explicit global management authority until scoped rules are added.
                if (!hasManageGlobal)
                    throw Forbidden($"Managing provider '{providerName}' requires global permission management authority.");
                return;
        }
    }
    private async Task<bool> HasDirectGlobalReadAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        await batchPreloader.PreloadAsync(
            [(PermissionProviderNames.User, ScopedPermissionKey.BuildUser(actorId))],
            cancellationToken);
        var key = ScopedPermissionKey.BuildUser(actorId);
        return await grants.AnyAsync(p => p.ProviderName == "U" && p.ProviderKey == key &&
            (p.Name == PermissionWorkspacePermissions.Permissions.Default || p.Name == PermissionWorkspacePermissions.Permissions.Manage), cancellationToken);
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
        await PreloadActorTargetsInScopeAsync(actorId, companyId, branchId, cancellationToken);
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
            if (options.Value.GlobalOnlyPermissions.Contains(permission))
                throw Forbidden($"Permission '{permission}' can only be delegated by a global permission administrator.");
        }
        using var _ = currentOrganization.Change(companyId, branchId);
        await PreloadActorTargetsInScopeAsync(actorId, companyId, branchId, cancellationToken);
        foreach (var permission in permissionNames)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!await permissionChecker.IsAssignedAsync(actor, permission))
                throw Forbidden($"Delegation limit exceeded: you cannot grant '{permission}' because you do not hold it in this target scope.");
        }
    }
    private async Task PreloadActorTargetsInScopeAsync(
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        var roleNames = await evaluationCache.GetEffectiveRoleNamesAsync(actorId, companyId, branchId, cancellationToken);
        var targets = new List<(string ProviderName, string ProviderKey)>(3 + roleNames.Count)
        {
            (PermissionProviderNames.User, ScopedPermissionKey.BuildUser(actorId)),
            (PermissionProviderNames.UserCompany, ScopedPermissionKey.BuildUserCompany(actorId, companyId))
        };
        if (branchId.HasValue)
            targets.Add((PermissionProviderNames.UserCompanyBranch,  ScopedPermissionKey.BuildUserCompanyBranch(actorId,  companyId,
branchId.Value)));
        foreach (var roleName in roleNames)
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
