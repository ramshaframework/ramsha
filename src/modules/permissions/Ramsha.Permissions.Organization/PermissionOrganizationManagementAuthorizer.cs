using Microsoft.Extensions.Options;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Application;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Security.Claims;
namespace Ramsha.Permissions.Organization;
public sealed class PermissionOrganizationManagementAuthorizer(WorkspacePermissionManagementAuthorizer workspace,
    IPrincipalAccessor principal, IPermissionChecker checker, ICurrentOrganization current,
    IOrganizationScopeAccessValidator access, IOptions<PermissionWorkspaceOptions> options) : IOrganizationManagementAuthorizer
{
    public async Task AuthorizeAsync(string permissionName, Guid? companyId = null, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        if (permissionName != OrganizationPermissions.RoleAssignments.Default && permissionName != OrganizationPermissions.RoleAssignments.Manage)
        { await new OrganizationManagementAuthorizer(principal, checker).AuthorizeAsync(permissionName, companyId, branchId, cancellationToken); return; }
        var (actor, actorId) = await workspace.RequireAuthenticatedActiveActorAsync(cancellationToken);
        if (await workspace.HasGlobalManagementAsync(actor, actorId, cancellationToken)) return;
        if (!companyId.HasValue) throw new RamshaErrorException(RamshaResultStatus.Forbidden);
        if (permissionName == OrganizationPermissions.RoleAssignments.Default && await workspace.CanReadScopeAsync(actor, actorId, companyId.Value, branchId, cancellationToken)) return;
        var member = branchId.HasValue ? await access.HasScopeAccessAsync(actorId, companyId.Value, branchId, cancellationToken)
            : await access.HasAllBranchesAccessAsync(actorId, companyId.Value, cancellationToken);
        if (member)
        {
            using var scope = current.Change(companyId, branchId);
            if (await checker.IsAssignedAsync(actor, options.Value.ManageRoleAssignmentsPermissionName) ||
                await checker.IsAssignedAsync(actor, options.Value.ManagePermissionName)) return;
        }
        throw new RamshaErrorException(RamshaResultStatus.Forbidden);
    }
}
public sealed class PermissionRoleAssignmentPolicy(IScopedRoleAssignmentAuthorizer authorization, IPermissionIdentityDirectory identity,
    IPermissionAuditService audit, IPermissionBatchPreloader preloader, IPermissionEvaluationCacheInvalidator evaluation)
    : IOrganizationRoleAssignmentPolicy
{
    public async Task AuthorizeWriteAsync(Guid targetUserId, Guid roleId, Guid companyId, Guid? branchId, bool activating, CancellationToken cancellationToken = default)
    {
        var actor = await authorization.GetCurrentActorAsync(cancellationToken);
        var role = await identity.FindRoleByIdAsync(roleId, cancellationToken) ?? throw new RamshaErrorException(RamshaResultStatus.NotFound);
        await authorization.AuthorizeWriteAsync(actor.UserId, targetUserId, roleId, role.Name ?? "", companyId, branchId, activating, cancellationToken);
    }
    public async Task OnCommittedAsync(string operation, OrganizationRoleAssignmentDto row, CancellationToken cancellationToken = default)
    {
        preloader.Clear(); evaluation.Clear();
        await audit.RecordAsync(new(operation, "R", null, row.UserId, row.RoleId, null, row.CompanyId, row.BranchId, row, true), cancellationToken);
    }
}
