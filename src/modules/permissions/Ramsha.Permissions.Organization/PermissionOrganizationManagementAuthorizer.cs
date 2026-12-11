using Microsoft.Extensions.Options;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Security.Claims;
namespace Ramsha.Permissions.Organization;
public sealed class PermissionOrganizationManagementAuthorizer(IScopedRoleAssignmentAuthorizer workspace,
    IPrincipalAccessor principal, IPermissionChecker checker, ICurrentOrganization current,
    IOrganizationScopeAccessValidator access, IOptions<PermissionManagementOptions> options) : IOrganizationManagementAuthorizer
{
    public async Task AuthorizeAsync(string permissionName, Guid? companyId = null, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        if (permissionName != OrganizationPermissions.RoleAssignments.Default && permissionName != OrganizationPermissions.RoleAssignments.Manage)
        { await new OrganizationManagementAuthorizer(principal, checker).AuthorizeAsync(permissionName, companyId, branchId, cancellationToken); return; }
        var actorId = (await workspace.GetCurrentActorAsync(cancellationToken)).UserId;
        if ((await workspace.EvaluateCapabilitiesAsync(actorId, cancellationToken)).HasManageGlobal) return;
        if (!companyId.HasValue) throw new RamshaErrorException(RamshaResultStatus.Forbidden);
        if (permissionName == OrganizationPermissions.RoleAssignments.Default && await workspace.CanReadScopeAsync(actorId, companyId.Value, branchId, cancellationToken)) return;
        var member = branchId.HasValue ? await access.HasScopeAccessAsync(actorId, companyId.Value, branchId, cancellationToken)
            : await access.HasAllBranchesAccessAsync(actorId, companyId.Value, cancellationToken);
        if (member)
        {
            using var scope = current.Change(companyId, branchId);
            if (await checker.IsAssignedAsync(principal.Principal!, options.Value.ManageRoleAssignmentsPermissionName) ||
                await checker.IsAssignedAsync(principal.Principal!, options.Value.ManagePermissionName)) return;
        }
        throw new RamshaErrorException(RamshaResultStatus.Forbidden);
    }
}
public sealed class PermissionRoleAssignmentPolicy(IScopedRoleAssignmentAuthorizer authorization, IRoleFinder<Guid> roles,
    IPermissionAuditWriter audit, IPermissionBatchPreloader preloader, IPermissionEvaluationCacheInvalidator evaluation)
    : IOrganizationRoleAssignmentPolicy
{
    public async Task AuthorizeWriteAsync(Guid targetUserId, Guid roleId, Guid companyId, Guid? branchId, bool activating, CancellationToken cancellationToken = default)
    {
        var actor = await authorization.GetCurrentActorAsync(cancellationToken);
        var role = await roles.FindAsync(roleId, cancellationToken) ?? throw new RamshaErrorException(RamshaResultStatus.NotFound);
        await authorization.AuthorizeWriteAsync(actor.UserId, targetUserId, roleId, role.Name ?? "", companyId, branchId, activating, cancellationToken);
    }
    public async Task OnCommittedAsync(string operation, OrganizationRoleAssignmentDto row, CancellationToken cancellationToken = default)
    {
        preloader.Clear(); evaluation.Clear();
        await audit.RecordAsync(new(operation, row.BranchId.HasValue ? "RCB" : "RC", null, row.UserId, row.RoleId, null, row.CompanyId, row.BranchId, row, true), cancellationToken);
    }
}
