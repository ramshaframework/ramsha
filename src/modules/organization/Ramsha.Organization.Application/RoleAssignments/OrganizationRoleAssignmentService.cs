using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Application;

/// <summary>
/// Application service managing company- and branch-scoped role assignments.
/// </summary>
public class OrganizationRoleAssignmentService(
    IRepository<RoleCompanyAssignment> companies,
    IRepository<RoleBranchAssignment> branches,
    IUserFinder<Guid> users,
    IRoleFinder<Guid> roles,
    IOrganizationScopeAccessValidator access,
    IOrganizationManagementAuthorizer authorizer,
    IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions,
    IEnumerable<IOrganizationRoleAssignmentPolicy>? policies = null,
    IEnumerable<IOrganizationChangeHandler>? changeHandlers = null,
    OrganizationRoleAssignmentQueryService? queries = null)
    : OrganizationApplicationServiceBase(authorizer, work, revisions, changeHandlers), IOrganizationRoleAssignmentService
{
    /// <inheritdoc />
    public virtual async Task<PagedResultDto<OrganizationRoleAssignmentListItemDto>> QueryAsync(OrganizationRoleAssignmentQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        // All-company reads require unscoped authority; optional filters never bypass authorization.
        await Authorize(OrganizationPermissions.RoleAssignments.Default, cancellationToken, query.CompanyId, query.BranchId);
        query = query with { PageNumber = Math.Clamp(query.PageNumber, 1, int.MaxValue / 100), PageSize = Math.Clamp(query.PageSize, 1, 100) };
        return await (queries ?? throw new NotSupportedException()).QueryAsync(query, cancellationToken);
    }

    private static OrganizationRoleAssignmentDto Dto(RoleCompanyAssignment x) => new(x.Id, x.UserId, x.RoleId, x.CompanyId, null, x.IsActive, x.ExpiresAtUtc);
    private static OrganizationRoleAssignmentDto Dto(RoleBranchAssignment x) => new(x.Id, x.UserId, x.RoleId, x.CompanyId, x.BranchId, x.IsActive, x.ExpiresAtUtc);

    private async Task<OrganizationRoleAssignmentDto> Find(Guid id, CancellationToken ct)
        => await companies.ReadOnlyAsync(x => x.Id == id, cancellationToken: ct) is { } company
            ? Dto(company)
            : await branches.ReadOnlyAsync(x => x.Id == id, cancellationToken: ct) is { } branch
                ? Dto(branch)
                : throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.RoleAssignmentWasNotFound);

    /// <inheritdoc />
    public virtual async Task<IReadOnlyList<OrganizationRoleAssignmentDto>> GetAsync(Guid userId, Guid companyId, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.RoleAssignments.Default, cancellationToken, companyId, branchId);
        // Exact target and permission check precede filtering/paging; no global 500-row truncation.
        return branchId.HasValue
            ? (await branches.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId && x.BranchId == branchId.Value, cancellationToken: cancellationToken)).Select(Dto).ToArray()
            : (await companies.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken)).Select(Dto).ToArray();
    }

    /// <inheritdoc />
    public virtual async Task<OrganizationRoleAssignmentDto> CreateAsync(CreateOrganizationRoleAssignment input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.RoleAssignments.Manage, cancellationToken, input.CompanyId, input.BranchId);
        return await Mutate(async () =>
        {
            await AuthorizePolicies(input.UserId, input.RoleId, input.CompanyId, input.BranchId, true, cancellationToken);
            await ValidateTarget(input.UserId, input.RoleId, input.CompanyId, input.BranchId, input.ExpiresAtUtc, cancellationToken);
            OrganizationRoleAssignmentDto dto;
            if (input.BranchId is { } branchId)
            {
                if (await branches.AnyAsync(x => x.UserId == input.UserId && x.RoleId == input.RoleId && x.CompanyId == input.CompanyId && x.BranchId == branchId, cancellationToken))
                {
                    throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.RoleBranchAssignmentAlreadyExists);
                }

                var row = new RoleBranchAssignment(input.UserId, input.RoleId, input.CompanyId, branchId, input.ExpiresAtUtc);
                await branches.AddAsync(row, cancellationToken: cancellationToken);
                dto = Dto(row);
            }
            else
            {
                if (await companies.AnyAsync(x => x.UserId == input.UserId && x.RoleId == input.RoleId && x.CompanyId == input.CompanyId, cancellationToken))
                {
                    throw Conflict().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.RoleCompanyAssignmentAlreadyExists);
                }

                var row = new RoleCompanyAssignment(input.UserId, input.RoleId, input.CompanyId, input.ExpiresAtUtc);
                await companies.AddAsync(row, cancellationToken: cancellationToken);
                dto = Dto(row);
            }

            Notify("RoleAccess.Create", dto);
            return dto;
        }, cancellationToken, input.UserId, input.CompanyId);
    }

    /// <inheritdoc />
    public virtual async Task<OrganizationRoleAssignmentDto> UpdateAsync(Guid id, UpdateOrganizationRoleAssignment input, CancellationToken cancellationToken = default)
    {
        // Read target only; it is not returned or mutated before authorization.
        var target = await Find(id, cancellationToken);
        await Authorize(OrganizationPermissions.RoleAssignments.Manage, cancellationToken, target.CompanyId, target.BranchId);
        return await Mutate(async () =>
        {
            await AuthorizePolicies(target.UserId, target.RoleId, target.CompanyId, target.BranchId, input.IsActive, cancellationToken);
            if (input.IsActive)
            {
                await ValidateTarget(target.UserId, target.RoleId, target.CompanyId, target.BranchId, input.ExpiresAtUtc, cancellationToken);
            }

            OrganizationRoleAssignmentDto dto;
            if (target.BranchId.HasValue)
            {
                var row = await branches.FindAsync(x => x.Id == id, cancellationToken: cancellationToken)
                    ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.RoleAssignmentWasNotFound);
                row.Update(input.IsActive, input.ExpiresAtUtc);
                dto = Dto(row);
            }
            else
            {
                var row = await companies.FindAsync(x => x.Id == id, cancellationToken: cancellationToken)
                    ?? throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.RoleAssignmentWasNotFound);
                row.Update(input.IsActive, input.ExpiresAtUtc);
                dto = Dto(row);
            }

            Notify("RoleAccess.Update", dto);
            return dto;
        }, cancellationToken, target.UserId, target.CompanyId);
    }

    /// <inheritdoc />
    public virtual async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var target = await Find(id, cancellationToken);
        await Authorize(OrganizationPermissions.RoleAssignments.Manage, cancellationToken, target.CompanyId, target.BranchId);
        await Mutate(async () =>
        {
            await AuthorizePolicies(target.UserId, target.RoleId, target.CompanyId, target.BranchId, false, cancellationToken);
            if (target.BranchId.HasValue)
            {
                await branches.DeleteRangeAsync(await branches.GetListAsync(x => x.Id == id, cancellationToken: cancellationToken), cancellationToken: cancellationToken);
            }
            else
            {
                await companies.DeleteRangeAsync(await companies.GetListAsync(x => x.Id == id, cancellationToken: cancellationToken), cancellationToken: cancellationToken);
            }

            Notify("RoleAccess.Delete", target);
            return true;
        }, cancellationToken, target.UserId, target.CompanyId);
    }

    private async Task AuthorizePolicies(Guid user, Guid role, Guid company, Guid? branch, bool activating, CancellationToken ct)
    {
        foreach (var policy in policies ?? [])
        {
            await policy.AuthorizeWriteAsync(user, role, company, branch, activating, ct);
        }
    }

    private void Notify(string operation, OrganizationRoleAssignmentDto dto)
    {
        work.Current!.OnCompleted(async () =>
        {
            foreach (var policy in policies ?? [])
            {
                await policy.OnCommittedAsync(operation, dto, CancellationToken.None);
            }
        });
    }

    private async Task ValidateTarget(Guid userId, Guid roleId, Guid companyId, Guid? branchId, DateTimeOffset? expiresAtUtc, CancellationToken ct)
    {
        if (companyId == Guid.Empty || branchId == Guid.Empty || await users.FindAsync(userId, ct) is not { IsLockedOut: false })
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidOrLockedTargetUser);
        }

        if (await roles.FindAsync(roleId, ct) is null)
        {
            throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.RoleWasNotFound);
        }

        if (branchId.HasValue ? !await access.HasScopeAccessAsync(userId, companyId, branchId, ct) : !await access.HasAllBranchesAccessAsync(userId, companyId, ct))
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.TargetUserDoesNotHaveAccessToThisOrganizationScope);
        }

        if (expiresAtUtc.HasValue && expiresAtUtc <= DateTimeOffset.UtcNow)
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ExpirationMustBeInTheFuture);
        }
    }
}
