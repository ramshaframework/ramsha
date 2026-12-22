using Microsoft.Extensions.Options;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Security.Claims;

namespace Ramsha.Organization.Permissions;

/// <summary>
/// Organization management authorizer extending scope authorization with permissions workspace delegation for role assignments.
/// </summary>
public sealed class PermissionOrganizationManagementAuthorizer(
    IPermissionManagementAccess workspace,
    IPrincipalAccessor principal,
    IPermissionChecker checker,
    ICurrentOrganization current,
    IOrganizationScopeAccessValidator access,
    IOptions<PermissionManagementOptions> options,
    IOrganizationScopeManagementAuthorizer? scoped = null) : IOrganizationManagementAuthorizer
{
    /// <inheritdoc />
    public async Task AuthorizeAsync(string permissionName, Guid? companyId = null, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        if (scoped is not null)
        {
            try
            {
                await scoped.AuthorizeAsync(permissionName, companyId, branchId, cancellationToken);
                return;
            }
            catch (RamshaErrorException error) when ((int)error.Status == 403 &&
                permissionName is OrganizationPermissions.RoleAssignments.Default or OrganizationPermissions.RoleAssignments.Manage)
            {
                // Preserve the pre-existing Permissions workspace delegation path for roles only.
            }
        }
        else if (permissionName is not (OrganizationPermissions.RoleAssignments.Default or OrganizationPermissions.RoleAssignments.Manage))
        {
            throw new RamshaErrorException(RamshaResultStatus.Forbidden);
        }

        var (actor, actorId) = await workspace.RequireAuthenticatedActiveActorAsync(cancellationToken);
        if ((await workspace.EvaluateActorCapabilitiesAsync(actor, actorId, cancellationToken)).HasManageGlobal)
        {
            return;
        }

        if (!companyId.HasValue)
        {
            throw new RamshaErrorException(RamshaResultStatus.Forbidden);
        }

        if (permissionName == OrganizationPermissions.RoleAssignments.Default &&
            await workspace.CanReadScopeAsync(actor, actorId, companyId.Value, branchId, cancellationToken))
        {
            return;
        }

        var member = branchId.HasValue
            ? await access.HasScopeAccessAsync(actorId, companyId.Value, branchId, cancellationToken)
            : await access.HasAllBranchesAccessAsync(actorId, companyId.Value, cancellationToken);
        if (member)
        {
            using var scope = current.Change(companyId, branchId);
            if (await checker.IsAssignedAsync(principal.Principal!, options.Value.ManageRoleAssignmentsPermissionName) ||
                await checker.IsAssignedAsync(principal.Principal!, options.Value.ManagePermissionName))
            {
                return;
            }
        }

        throw new RamshaErrorException(RamshaResultStatus.Forbidden);
    }
}

/// <summary>
/// Enforces delegated permission policies and writes audit entries for scoped role assignment changes.
/// </summary>
public sealed class PermissionRoleAssignmentPolicy(
    IScopedRoleAssignmentAuthorizer authorization,
    IPermissionManagementAccess workspace,
    IRoleFinder<Guid> roles,
    IPermissionAuditWriter audit,
    IPermissionBatchPreloader preloader,
    IPermissionEvaluationCacheInvalidator evaluation)
    : IOrganizationRoleAssignmentPolicy
{
    /// <inheritdoc />
    public async Task AuthorizeWriteAsync(Guid targetUserId, Guid roleId, Guid companyId, Guid? branchId, bool activating, CancellationToken cancellationToken = default)
    {
        var (_, actorId) = await workspace.RequireAuthenticatedActiveActorAsync(cancellationToken);
        var role = await roles.FindAsync(roleId, cancellationToken) ?? throw new RamshaErrorException(RamshaResultStatus.NotFound);
        await authorization.AuthorizeWriteAsync(actorId, targetUserId, roleId, role.Name ?? "", companyId, branchId, activating, cancellationToken);
    }

    /// <inheritdoc />
    public async Task OnCommittedAsync(string operation, OrganizationRoleAssignmentDto row, CancellationToken cancellationToken = default)
    {
        preloader.Clear();
        evaluation.Clear();
        await audit.RecordAsync(new(operation, row.BranchId.HasValue ? "RCB" : "RC", null, row.UserId, row.RoleId, null, row.CompanyId, row.BranchId, row, true), cancellationToken);
    }
}
