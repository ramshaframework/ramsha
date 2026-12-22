using System.Security.Claims;
using Microsoft.Extensions.Options;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Resource-aware <see cref="IPermissionManagementAuthorizer"/> protecting BOTH
/// Ramsha's canonical <c>/api/permissions/*</c> endpoints and ERP workspace endpoints.
/// Enforces authentication, active actor/target state, company/branch ownership,
/// shared-role global authority, self-escalation prevention, and delegated grant ceilings.
/// </summary>
public sealed class PermissionManagementAuthorizer(
    IPrincipalAccessor principalAccessor,
    IPermissionChecker permissionChecker,
    PermissionProviderResolversManager resolversManager,
    IPermissionRepository grants,
    IOptions<PermissionManagementOptions> options,
    IUserFinder<Guid> userFinder,
    IRoleFinder<Guid> roleFinder,
    IScopedRoleAssignmentReader roleAssignments,
    IRolePermissionKeyProvider globalRoleKeys,
    ICurrentOrganization currentOrganization,
    IOrganizationScopeAccessValidator orgAccessValidator,
    ScopedPermissionEvaluationCache evaluationCache,
    IPermissionBatchPreloader batchPreloader,
    IPermissionPolicyAccessor? policyAccessor = null)
    : IPermissionManagementAuthorizer, IScopedRoleAssignmentAuthorizer, IPermissionManagementAccess
{
    private Task<PermissionPolicySnapshot> PolicyAsync()
        => policyAccessor?.GetAsync() ?? Task.FromResult(PermissionPolicySnapshot.Default);

    /// <inheritdoc />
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
                {
                    throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToViewThePermissionCatalog);
                }

                return;
            }
            case PermissionManagementOperation.ReadAssignments:
                await AuthorizeTargetAsync(actor, actorId, resource.ProviderName, resource.ProviderKey, changes: null, isUpdate: false, cancellationToken);
                return;
            case PermissionManagementOperation.UpdateAssignments:
                await AuthorizeTargetAsync(actor, actorId, resource.ProviderName, resource.ProviderKey, resource.Changes, isUpdate: true, cancellationToken);
                return;
            default:
                throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UnsupportedPermissionManagementOperation);
        }
    }

    /// <inheritdoc />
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
        {
            throw new RamshaErrorException(RamshaResultStatus.Unauthenticated).WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.AuthenticationIsRequired);
        }

        return actor;
    }

    /// <inheritdoc />
    public async Task<(ClaimsPrincipal Actor, Guid ActorUserId)> RequireAuthenticatedActiveActorAsync(
        CancellationToken cancellationToken = default)
    {
        var actor = principalAccessor.Principal ?? new ClaimsPrincipal();
        if (!PrincipalUserIdHelper.TryGetAuthenticatedUserId(actor, out var actorId))
        {
            throw new RamshaErrorException(RamshaResultStatus.Unauthenticated).WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.AuthenticationIsRequired);
        }

        if (!await evaluationCache.IsActiveUserAsync(actorId, cancellationToken))
        {
            throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YourAccountIsInactiveOrLocked);
        }

        return (actor, actorId);
    }

    /// <summary>Checks whether the actor holds a direct global <c>ManageGlobal</c> user grant.</summary>
    public async Task<bool> HasGlobalManagementAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        // ManageGlobal is defined with provider ["U"] only, so scoped grants can never satisfy it.
        return await grants.AnyAsync(
            p => p.ProviderName == PermissionProviderNames.User &&
                p.ProviderKey == ScopedPermissionKey.BuildUser(actorId) &&
                p.Name == options.Value.ManageGlobalPermissionName &&
                !p.IsDenied,
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ActorPermissionCapabilities> EvaluateActorCapabilitiesAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        var hasManageGlobal = await HasGlobalManagementAsync(actor, actorId, cancellationToken);
        var policy = await PolicyAsync();
        var registeredProviders = resolversManager.PermissionResolvers
            .Select(r => r.GetProviderName())
            .ToHashSet(StringComparer.Ordinal);
        if (hasManageGlobal)
        {
            var all = PermissionProviderNames.StandardOrder
                .Where(p => registeredProviders.Contains(p) && policy.CanManage(p))
                .Concat(registeredProviders.Where(p => !PermissionProviderNames.StandardOrder.Contains(p) && policy.CanManage(p)))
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
                if (await HasScopedPermissionAsync(actor, actorId, company.Id, null, options.Value.ManagePermissionName, cancellationToken))
                {
                    canManageCompany = true;
                    canManageBranch = true;
                    canReadScoped = true;
                    break;
                }

                if (await HasScopedPermissionAsync(actor, actorId, company.Id, null, options.Value.ManageRoleAssignmentsPermissionName, cancellationToken) ||
                    await HasScopedPermissionAsync(actor, actorId, company.Id, null, options.Value.PermissionName, cancellationToken))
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
                    if (await HasScopedPermissionAsync(actor, actorId, company.Id, branch.Id, options.Value.ManagePermissionName, cancellationToken))
                    {
                        canManageBranch = true;
                        canReadScoped = true;
                        break;
                    }

                    if (!canReadScoped &&
                        (await HasScopedPermissionAsync(actor, actorId, company.Id, branch.Id, options.Value.ManageRoleAssignmentsPermissionName, cancellationToken) ||
                         await HasScopedPermissionAsync(actor, actorId, company.Id, branch.Id, options.Value.PermissionName, cancellationToken)))
                    {
                        canReadScoped = true;
                    }
                }
            }
        }

        var providers = new List<string>();
        if (canManageCompany && registeredProviders.Contains(PermissionProviderNames.UserCompany))
        {
            providers.Add(PermissionProviderNames.UserCompany);
        }

        if (canManageCompany && registeredProviders.Contains(PermissionProviderNames.RoleCompany))
        {
            providers.Add(PermissionProviderNames.RoleCompany);
        }

        if (canManageBranch && registeredProviders.Contains(PermissionProviderNames.RoleCompanyBranch))
        {
            providers.Add(PermissionProviderNames.RoleCompanyBranch);
        }

        if (canManageBranch && registeredProviders.Contains(PermissionProviderNames.UserCompanyBranch))
        {
            providers.Add(PermissionProviderNames.UserCompanyBranch);
        }

        return new ActorPermissionCapabilities(
            actorId,
            false,
            HasManageGlobal: false,
            CanReadCatalog: canReadScoped,
            ManageableProviders: providers.Where(policy.CanManage).ToArray());
    }

    /// <inheritdoc />
    public async Task<bool> CanReadScopeAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        if (await HasGlobalManagementAsync(actor, actorId, cancellationToken))
        {
            return true;
        }

        var allowedMembership = branchId is null
            ? await evaluationCache.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken)
            : await evaluationCache.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken);
        if (!allowedMembership)
        {
            return false;
        }

        return await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.PermissionName, cancellationToken)
            || await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.ManagePermissionName, cancellationToken)
            || await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.ManageRoleAssignmentsPermissionName, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> CanUpdateScopeAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid companyId,
        Guid? branchId,
        CancellationToken cancellationToken = default)
    {
        if (await HasGlobalManagementAsync(actor, actorId, cancellationToken))
        {
            return true;
        }

        var allowedMembership = branchId is null
            ? await evaluationCache.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken)
            : await evaluationCache.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken);
        if (!allowedMembership)
        {
            return false;
        }

        return await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.ManagePermissionName, cancellationToken);
    }

    /// <summary>Authorizes creating, updating, or activating a scoped role assignment subject to delegation ceilings.</summary>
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
        var organizationPermission = options.Value.OrganizationRoleAssignmentPermissionName;
        // The optional Organization bridge preserves direct-U administrators of this exact
        // capability without turning GlobalOrganizationAccess into permission-management authority.
        if (!hasManageGlobal && !string.IsNullOrEmpty(organizationPermission))
        {
            hasManageGlobal = await grants.AnyAsync(
                p => p.ProviderName == PermissionProviderNames.User &&
                    p.ProviderKey == ScopedPermissionKey.BuildUser(actorId) &&
                    p.Name == organizationPermission &&
                    !p.IsDenied,
                cancellationToken);
        }

        if (!hasManageGlobal)
        {
            var allowedMembership = branchId is null
                ? await evaluationCache.HasAllBranchesAccessAsync(actorId, companyId, cancellationToken)
                : await evaluationCache.HasScopeAccessAsync(actorId, companyId, branchId, cancellationToken);
            if (!allowedMembership)
            {
                throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHaveOrganizationScopeAccessToManageRole);
            }

            var canAssign =
                await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.ManageRoleAssignmentsPermissionName, cancellationToken)
                || await HasScopedPermissionAsync(actor, actorId, companyId, branchId, options.Value.ManagePermissionName, cancellationToken);
            if (!canAssign && !string.IsNullOrEmpty(organizationPermission))
            {
                canAssign = await HasScopedPermissionAsync(actor, actorId, companyId, branchId, organizationPermission, cancellationToken);
            }

            if (!canAssign)
            {
                throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToManageScopedRoleAssignments);
            }
        }

        if (isActivatingOrCreating && targetUserId == actorId)
        {
            throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouCannotAssignOrActivateARoleForYourOwn);
        }

        // Prevent a delegated manager from bypassing the UC/UCB delegation ceiling by
        // assigning a role that carries permissions they do not effectively hold in this scope.
        if (isActivatingOrCreating && !hasManageGlobal)
        {
            if (branchId.HasValue)
            {
                await EnsureRoleDelegationAsync(actor, actorId, exactRoleName, companyId, branchId, cancellationToken);
            }
            else
            {
                await EnsureRoleDelegationAsync(actor, actorId, exactRoleName, companyId, null, cancellationToken);
                // A company assignment also consumes existing overrides in each accessible branch.
                foreach (var branch in await orgAccessValidator.GetAccessibleBranchesAsync(targetUserId, companyId, cancellationToken))
                {
                    await EnsureRoleDelegationAsync(actor, actorId, exactRoleName, companyId, branch.Id, cancellationToken);
                }
            }
        }
    }

    private async Task EnsureRoleDelegationAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        string roleName,
        Guid companyId,
        Guid? branchId,
        CancellationToken ct)
    {
        var policy = await PolicyAsync();
        var includeCompany = !branchId.HasValue || policy.RoleCompanyInheritance;
        var companyKey = ScopedPermissionKey.BuildRoleCompany(roleName, companyId);
        var branchKey = branchId.HasValue ? ScopedPermissionKey.BuildRoleCompanyBranch(roleName, companyId, branchId.Value) : null;
        var rows = await grants.ReadOnlyListAsync(
            p => (includeCompany && p.ProviderName == PermissionProviderNames.RoleCompany && p.ProviderKey == companyKey) ||
                (branchKey != null && p.ProviderName == PermissionProviderNames.RoleCompanyBranch && p.ProviderKey == branchKey),
            cancellationToken: ct);
        var denied = rows.Where(p => p.IsDenied).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var allowed = rows.Where(p => !p.IsDenied && !denied.Contains(p.Name))
            .Select(p => p.Name).Distinct(StringComparer.Ordinal).ToArray();
        await EnsureActorHoldsAllPermissionsInScopeAsync(actor, actorId, companyId, branchId, allowed, ct);
    }

    private async Task<string[]> GetEnablingNamesAsync(
        string provider,
        string key,
        IReadOnlyList<PermissionInput>? changes,
        CancellationToken ct)
    {
        if (changes is null)
        {
            return [];
        }

        var inputs = changes.Where(c => c is not null && !string.IsNullOrWhiteSpace(c.Name)).ToArray();
        var enabling = inputs.Where(c => c.IsEnabled).Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        string? parentProvider = null, parentKey = null;
        if (provider == PermissionProviderNames.UserCompanyBranch &&
            ScopedPermissionKey.TryParseUserCompanyBranch(key, out var user, out var company, out _))
        {
            parentProvider = PermissionProviderNames.UserCompany;
            parentKey = ScopedPermissionKey.BuildUserCompany(user, company);
        }
        else if (provider == PermissionProviderNames.RoleCompanyBranch &&
            ScopedPermissionKey.TryParseRoleCompanyBranch(key, out var role, out company, out _))
        {
            parentProvider = PermissionProviderNames.RoleCompany;
            parentKey = ScopedPermissionKey.BuildRoleCompany(role, company);
        }

        if (parentProvider is not null)
        {
            var removed = inputs.Where(c => c.RemovesDirectState).Select(c => c.Name).ToArray();
            if (removed.Length > 0)
            {
                var denials = (await grants.ReadOnlyListAsync(
                    p => p.ProviderName == provider && p.ProviderKey == key && p.IsDenied && removed.Contains(p.Name),
                    cancellationToken: ct)).Select(p => p.Name).ToArray();
                if (denials.Length > 0)
                {
                    enabling.UnionWith((await grants.ReadOnlyListAsync(
                        p => p.ProviderName == parentProvider && p.ProviderKey == parentKey && !p.IsDenied && denials.Contains(p.Name),
                        cancellationToken: ct)).Select(p => p.Name));
                }
            }
        }

        // Restoring inheritance can be a privilege increase, including through legacy DELETE/false.
        return enabling.ToArray();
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
        {
            throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.ProviderNameAndProviderKeyAreRequired);
        }

        if (!resolversManager.PermissionResolvers.Any(r => string.Equals(r.GetProviderName(), providerName, StringComparison.Ordinal)))
        {
            throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.UnknownPermissionProvider, providerName);
        }

        var hasManageGlobal = await HasGlobalManagementAsync(actor, actorId, cancellationToken);
        var enablingNames = isUpdate
            ? await GetEnablingNamesAsync(providerName, providerKey, changes, cancellationToken)
            : [];
        var policy = await PolicyAsync();
        if (isUpdate && !policy.CanManage(providerName))
        {
            var safeCleanup = changes is { Count: > 0 } && enablingNames.Length == 0 &&
                changes.All(c => c is not null && c.RemovesDirectState);
            if (!safeCleanup)
            {
                throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.ProviderManagementDisabled);
            }
        }

        switch (providerName)
        {
            case PermissionProviderNames.User:
            {
                if (!ScopedPermissionKey.TryParseUser(providerKey, out var targetUserId))
                {
                    throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidUserProviderKeyExpectedAValidNonEmptyUser);
                }

                var user = await userFinder.FindAsync(targetUserId, cancellationToken);
                if (user is null)
                {
                    throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.TargetUserWasNotFound);
                }

                if (isUpdate)
                {
                    if (!hasManageGlobal)
                    {
                        throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.GlobalUserUDirectGrantsRequireGlobalPermissionManagementAuthority);
                    }

                    if (targetUserId == actorId && enablingNames.Length > 0)
                    {
                        throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.SelfEscalationIsNotAllowedYouCannotGrantGlobalPermissions);
                    }

                    if (user.IsLockedOut && enablingNames.Length > 0)
                    {
                        throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CannotAddNewGrantsToALockedUserExistingGrants);
                    }
                }
                else
                {
                    if (!hasManageGlobal && !await HasDirectGlobalReadAsync(actorId, cancellationToken))
                    {
                        throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToReadGlobalUserU);
                    }
                }

                return;
            }
            case PermissionProviderNames.Role:
            {
                // Preserve exact stored RoleName match (never change casing/normalization).
                var role = await roleFinder.FindByNameAsync(providerKey, cancellationToken);
                if (role is null || !string.Equals(role.Name, providerKey, StringComparison.Ordinal))
                {
                    throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.RoleWasNotFound, providerKey);
                }

                // Roles in the current ERP model are shared across companies; a screen
                // company filter does not localize modifying R grants.
                if (isUpdate)
                {
                    if (!hasManageGlobal)
                    {
                        throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.SharedRoleRPermissionGrantsRequireGlobalPermissionManagementAuthority);
                    }

                    if (enablingNames.Length > 0)
                    {
                        var actorHoldsRole = await userFinder.HasRoleAsync(actorId, role.Id, cancellationToken);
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
                                {
                                    throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CannotGrantToARoleCurrentlyAssignedToYourOwn, name);
                                }
                            }
                        }
                    }
                }
                else
                {
                    if (!hasManageGlobal && !await HasDirectGlobalReadAsync(actorId, cancellationToken))
                    {
                        throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToReadSharedRoleR);
                    }
                }

                return;
            }
            case PermissionProviderNames.RoleCompany:
            case PermissionProviderNames.RoleCompanyBranch:
            {
                string roleName;
                Guid companyId;
                Guid? branchId = null;
                if (providerName == PermissionProviderNames.RoleCompany)
                {
                    if (!ScopedPermissionKey.TryParseRoleCompany(providerKey, out roleName, out companyId))
                    {
                        throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidRCKey);
                    }
                }
                else
                {
                    if (!ScopedPermissionKey.TryParseRoleCompanyBranch(providerKey, out roleName, out companyId, out var branch))
                    {
                        throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidRCBKey);
                    }

                    branchId = branch;
                }

                var role = await roleFinder.FindByNameAsync(roleName, cancellationToken)
                    ?? throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.RoleWasNotFound2);
                if (await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken) is not { IsActive: true })
                {
                    throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CompanyIsInactiveOrMissing);
                }

                if (branchId.HasValue && await orgAccessValidator.GetBranchAsync(companyId, branchId.Value, cancellationToken) is not { IsActive: true })
                {
                    throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidBranchOwnershipOrInactiveBranch);
                }

                if (!isUpdate)
                {
                    if (!await CanReadScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
                    {
                        throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CannotReadThisScope);
                    }

                    return;
                }

                if (!await CanUpdateScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
                {
                    throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CannotManageThisScope);
                }

                if (enablingNames.Length == 0)
                {
                    return;
                }

                var actorRoles = (await roleAssignments.FindCompanyRoleIdsAsync(actorId, companyId, cancellationToken)).ToHashSet();
                if (branchId.HasValue)
                {
                    actorRoles.UnionWith(await roleAssignments.FindBranchRoleIdsAsync(actorId, companyId, branchId.Value, cancellationToken));
                }
                else
                {
                    // RC changes also affect a role held through a branch assignment.
                    foreach (var branch in await orgAccessValidator.GetAccessibleBranchesAsync(actorId, companyId, cancellationToken))
                    {
                        actorRoles.UnionWith(await roleAssignments.FindBranchRoleIdsAsync(actorId, companyId, branch.Id, cancellationToken));
                    }
                }

                if (actorRoles.Contains(role.Id))
                {
                    throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CannotAddPermissionsToYourOwnScopedRoleAccess);
                }

                if (!hasManageGlobal)
                {
                    await EnsureActorHoldsAllPermissionsInScopeAsync(actor, actorId, companyId, branchId, enablingNames, cancellationToken);
                }

                return;
            }
            case PermissionProviderNames.UserCompany:
            {
                if (!ScopedPermissionKey.TryParseUserCompany(providerKey, out var targetUserId, out var companyId))
                {
                    throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidUCProviderKeyFormatResolveTheTargetThroughThe);
                }

                await AuthorizeScopedTargetAsync(actor, actorId, targetUserId, companyId, null, isUpdate, enablingNames, hasManageGlobal, cancellationToken);
                return;
            }
            case PermissionProviderNames.UserCompanyBranch:
            {
                if (!ScopedPermissionKey.TryParseUserCompanyBranch(providerKey, out var targetUserId, out var companyId, out var branchId))
                {
                    throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidUCBProviderKeyFormatResolveTheTargetThroughThe);
                }

                await AuthorizeScopedTargetAsync(actor, actorId, targetUserId, companyId, branchId, isUpdate, enablingNames, hasManageGlobal, cancellationToken);
                return;
            }
            default:
                // Any future custom provider requires explicit global management authority until scoped rules are added.
                if (!hasManageGlobal)
                {
                    throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.ManagingProviderRequiresGlobalPermissionManagementAuthority, providerName);
                }

                return;
        }
    }

    private async Task AuthorizeScopedTargetAsync(
        ClaimsPrincipal actor,
        Guid actorId,
        Guid targetUserId,
        Guid companyId,
        Guid? branchId,
        bool isUpdate,
        IReadOnlyCollection<string> enablingNames,
        bool hasManageGlobal,
        CancellationToken cancellationToken)
    {
        var user = await userFinder.FindAsync(targetUserId, cancellationToken)
            ?? throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.TargetUserWasNotFound);
        var company = await orgAccessValidator.GetCompanyAsync(companyId, cancellationToken);
        if (company is null || !company.IsActive)
        {
            throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.TargetCompanyWasNotFoundOrIsInactive);
        }

        if (branchId.HasValue)
        {
            var branch = await orgAccessValidator.GetBranchAsync(companyId, branchId.Value, cancellationToken);
            if (branch is null || !branch.IsActive)
            {
                throw NotFound().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.TargetBranchWasNotFoundIsInactiveOrDoesNot);
            }
        }

        if (!isUpdate)
        {
            if (!await CanReadScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
            {
                throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionToReadGrantsInThis);
            }

            return;
        }

        // Branchless management still requires AllBranches, not mere company membership.
        if (!await CanUpdateScopeAsync(actor, actorId, companyId, branchId, cancellationToken))
        {
            throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.YouDoNotHavePermissionManagementAccessInThisScope);
        }

        // Revoking stale grants does not require a currently active target membership.
        if (enablingNames.Count == 0)
        {
            return;
        }

        if (user.IsLockedOut)
        {
            throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.CannotAddNewGrantsToALockedUserExistingGrants);
        }

        if (!await evaluationCache.HasScopeAccessAsync(targetUserId, companyId, branchId, cancellationToken))
        {
            throw Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.TargetUserDoesNotHaveAccessToThisScopeExisting);
        }

        if (targetUserId == actorId)
        {
            throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.SelfEscalationIsNotAllowedYouCannotGrantScopedPermissions);
        }

        if (!hasManageGlobal)
        {
            await EnsureActorHoldsAllPermissionsInScopeAsync(actor, actorId, companyId, branchId, enablingNames, cancellationToken);
        }
    }

    private async Task<bool> HasDirectGlobalReadAsync(
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var key = ScopedPermissionKey.BuildUser(actorId);
        return await grants.AnyAsync(
            p => p.ProviderName == "U" &&
                p.ProviderKey == key &&
                !p.IsDenied &&
                (p.Name == options.Value.PermissionName || p.Name == options.Value.ManagePermissionName),
            cancellationToken);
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
        {
            return;
        }

        foreach (var permission in permissionNames)
        {
            if (permission == options.Value.ManageGlobalPermissionName || options.Value.GlobalOnlyPermissions.Contains(permission))
            {
                throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.PermissionCanOnlyBeDelegatedByAGlobalPermissionAdministrator, permission);
            }
        }

        using var _ = currentOrganization.Change(companyId, branchId);
        await PreloadActorTargetsInScopeAsync(actor, actorId, companyId, branchId, cancellationToken);
        foreach (var permission in permissionNames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await permissionChecker.IsAssignedAsync(actor, permission))
            {
                throw Forbidden().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.DelegationLimitExceededYouCannotGrantBecauseYouDoNot, permission);
            }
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
        {
            targets.Add((PermissionProviderNames.UserCompanyBranch, ScopedPermissionKey.BuildUserCompanyBranch(actorId, companyId, branchId.Value)));
        }

        targets.AddRange(roleTargets);
        foreach (var roleName in (await globalRoleKeys.GetRoleKeysAsync(actor)).Distinct(StringComparer.Ordinal))
        {
            targets.Add((PermissionProviderNames.Role, roleName));
        }

        await batchPreloader.PreloadAsync(targets, cancellationToken);
    }

    private static RamshaErrorException Forbidden(string? message = null)
        => new(RamshaResultStatus.Forbidden, message);

    private static RamshaErrorException Invalid(string? message = null)
        => new(RamshaResultStatus.Invalid, message);

    private static RamshaErrorException NotFound(string? message = null)
        => new(RamshaResultStatus.NotFound, message);
}
