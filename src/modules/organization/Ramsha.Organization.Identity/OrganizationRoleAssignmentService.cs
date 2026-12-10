using Ramsha.Common.Domain;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.UnitOfWork.Abstractions;
namespace Ramsha.Organization.Identity;

[ExplicitRegistration]
public class OrganizationRoleAssignmentService(IRepository<OrganizationRoleAssignment> assignments,
    IOrganizationRoleDirectory identity, IOrganizationScopeAccessValidator access,
    IOrganizationManagementAuthorizer authorizer, IUnitOfWorkManager work, IPermissionRevisionInvalidator revisions)
    : OrganizationApplicationServiceBase(authorizer, work, revisions), IOrganizationRoleAssignmentService
{
    private static OrganizationRoleAssignmentDto Dto(OrganizationRoleAssignment x) => new(x.Id, x.UserId, x.RoleId, x.CompanyId, x.BranchId, x.IsActive, x.ExpiresAtUtc);
    public virtual async Task<IReadOnlyList<OrganizationRoleAssignmentDto>> GetAsync(Guid userId, Guid companyId, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.RoleAssignments.Default, cancellationToken, companyId, branchId);
        // Exact target and permission check precede filtering/paging; no global 500-row truncation.
        return (await assignments.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId && x.BranchId == branchId, cancellationToken: cancellationToken)).Select(Dto).ToArray();
    }
    public virtual async Task<OrganizationRoleAssignmentDto> CreateAsync(CreateOrganizationRoleAssignment input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.RoleAssignments.Manage, cancellationToken, input.CompanyId, input.BranchId);
        return await Mutate(async () =>
        {
            await ValidateTarget(input.UserId, input.RoleId, input.CompanyId, input.BranchId, input.ExpiresAtUtc, cancellationToken);
            if (await assignments.AnyAsync(x => x.UserId == input.UserId && x.RoleId == input.RoleId && x.CompanyId == input.CompanyId && x.BranchId == input.BranchId, cancellationToken))
                throw Conflict("Role assignment already exists for this exact scope.");
            var row = new OrganizationRoleAssignment(input.UserId, input.RoleId, input.CompanyId, input.BranchId, input.ExpiresAtUtc);
            await assignments.AddAsync(row, cancellationToken: cancellationToken); return Dto(row);
        }, cancellationToken, input.UserId, input.CompanyId);
    }
    public virtual async Task<OrganizationRoleAssignmentDto> UpdateAsync(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken cancellationToken = default)
    {
        // Read target only; it is not returned or mutated before authorization.
        var target = await assignments.ReadOnlyAsync(x => x.Id == id, cancellationToken: cancellationToken) ?? throw Missing("Role assignment");
        await Authorize(OrganizationPermissions.RoleAssignments.Manage, cancellationToken, target.CompanyId, target.BranchId);
        return await Mutate(async () =>
        {
            var row = await assignments.FindAsync(x => x.Id == id, cancellationToken: cancellationToken) ?? throw Missing("Role assignment");
            if (input.IsActive) await ValidateTarget(row.UserId, row.RoleId, row.CompanyId, row.BranchId, input.ExpiresAtUtc, cancellationToken);
            row.Update(input.IsActive, input.ExpiresAtUtc); return Dto(row);
        }, cancellationToken, target.UserId, target.CompanyId);
    }
    public virtual async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var target = await assignments.ReadOnlyAsync(x => x.Id == id, cancellationToken: cancellationToken) ?? throw Missing("Role assignment");
        await Authorize(OrganizationPermissions.RoleAssignments.Manage, cancellationToken, target.CompanyId, target.BranchId);
        await Mutate(async () =>
        {
            var row = await assignments.FindAsync(x => x.Id == id, cancellationToken: cancellationToken);
            if (row is not null) await assignments.DeleteAsync(row, cancellationToken: cancellationToken); return true;
        }, cancellationToken, target.UserId, target.CompanyId);
    }
    private async Task ValidateTarget(Guid userId, Guid roleId, Guid companyId, Guid? branchId, DateTimeOffset? expiresAtUtc, CancellationToken ct)
    {
        if (companyId == Guid.Empty || branchId == Guid.Empty || !await identity.IsActiveUserAsync(userId, ct)) throw Invalid("Invalid or locked target user.");
        if (await identity.FindRoleAsync(roleId, ct) is null) throw Missing("Role");
        if (branchId.HasValue ? !await access.HasScopeAccessAsync(userId, companyId, branchId, ct) : !await access.HasAllBranchesAccessAsync(userId, companyId, ct))
            throw Invalid("Target user does not have access to this organization scope.");
        if (expiresAtUtc.HasValue && expiresAtUtc <= DateTimeOffset.UtcNow) throw Invalid("Expiration must be in the future.");
    }
}
