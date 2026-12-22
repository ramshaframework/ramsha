using System.Security.Claims;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;
using Ramsha.Security.Claims;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Application;

/// <summary>
/// Application service managing global, company, and branch organization access grants.
/// </summary>
public class OrganizationAccessService(
    IRepository<GlobalOrganizationAccess> global,
    IRepository<UserCompanyAccess> memberships,
    IRepository<UserBranchAccess> branchMemberships,
    IUserFinder<Guid> users,
    IOrganizationScopeAccessValidator access,
    IPrincipalAccessor principal,
    IOrganizationManagementAuthorizer authorizer,
    IUnitOfWorkManager work,
    IPermissionRevisionInvalidator revisions,
    IEnumerable<IOrganizationChangeHandler>? changeHandlers = null,
    OrganizationAccessQueryService? queries = null)
    : OrganizationApplicationServiceBase(authorizer, work, revisions, changeHandlers), IOrganizationAccessService
{
    /// <inheritdoc />
    public virtual async Task<PagedResultDto<UserOrganizationAccessSummaryDto>> GetUsersAsync(UserOrganizationAccessQuery query, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.Default, cancellationToken);
        ArgumentNullException.ThrowIfNull(query);
        query = query with { PageNumber = Math.Clamp(query.PageNumber, 1, int.MaxValue / 100), PageSize = Math.Clamp(query.PageSize, 1, 100) };
        return await (queries ?? throw new NotSupportedException()).GetUsersAsync(query, cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task<UserOrganizationAccessDetailDto> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.Default, cancellationToken);
        return await (queries ?? throw new NotSupportedException()).GetUserAsync(userId, cancellationToken);
    }

    /// <inheritdoc />
    public virtual async Task GrantGlobalAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.ManageGlobal, cancellationToken);
        if (userId == Guid.Empty || !await users.ExistsAsync(userId, cancellationToken))
        {
            throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.UserWasNotFound);
        }

        await Mutate(async () =>
        {
            if (!await global.AnyAsync(x => x.UserId == userId, cancellationToken))
            {
                await global.AddAsync(new(userId), cancellationToken: cancellationToken);
            }

            return true;
        }, cancellationToken, userId);
    }

    /// <inheritdoc />
    public virtual async Task RevokeGlobalAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.ManageGlobal, cancellationToken);
        await Mutate(async () =>
        {
            var row = await global.FindAsync(x => x.UserId == userId, cancellationToken: cancellationToken);
            if (row is not null)
            {
                await global.DeleteAsync(row, cancellationToken: cancellationToken);
            }

            return true;
        }, cancellationToken, userId);
    }

    /// <inheritdoc />
    public virtual async Task SetCompanyAccessAsync(Guid userId, Guid companyId, SetCompanyAccessRequest input, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId);
        if (userId == Guid.Empty || !await users.ExistsAsync(userId, cancellationToken))
        {
            throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.UserWasNotFound);
        }

        if (!Enum.IsDefined(input.BranchAccessMode))
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranchAccessMode);
        }

        var ids = (input.BranchIds ?? []).Distinct().ToArray();
        if (ids.Length > 1000 || ids.Contains(Guid.Empty) || input.BranchAccessMode == BranchAccessMode.AllBranches && ids.Length > 0)
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranchSelection);
        }

        await Mutate(async () =>
        {
            if (await access.GetCompanyAsync(companyId, cancellationToken) is not { IsActive: true })
            {
                throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ActiveCompanyWasNotFound);
            }

            foreach (var id in ids)
            {
                if (await access.GetBranchAsync(companyId, id, cancellationToken) is not { IsActive: true })
                {
                    throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchIsInactiveOrBelongsToAnotherCompany);
                }
            }

            var membership = await memberships.FindAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken);
            if (membership is null)
            {
                await memberships.AddAsync(new(userId, companyId, input.BranchAccessMode), cancellationToken: cancellationToken);
            }
            else
            {
                membership.ChangeBranchAccessMode(input.BranchAccessMode);
            }

            var existing = await branchMemberships.GetListAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken);
            await branchMemberships.DeleteRangeAsync(existing.Where(x => !ids.Contains(x.BranchId)), cancellationToken: cancellationToken);
            foreach (var id in ids.Except(existing.Select(x => x.BranchId)))
            {
                await branchMemberships.AddAsync(new(userId, companyId, id), cancellationToken: cancellationToken);
            }

            return true;
        }, cancellationToken, userId, companyId);
    }

    /// <inheritdoc />
    public virtual async Task AddBranchAccessAsync(Guid userId, Guid companyId, IReadOnlyList<Guid> branchIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(branchIds);
        var ids = branchIds.Distinct().ToArray();
        if (ids.Length is < 1 or > 1000 || ids.Contains(Guid.Empty))
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidBranchSelection);
        }

        // Authorization is over every requested addition, never the union of existing
        // access (which may include branches this delegate must not inspect/manage).
        foreach (var branch in ids)
        {
            await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId, branch);
        }

        if (await users.FindAsync(userId, cancellationToken) is not { IsLockedOut: false })
        {
            throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidOrLockedTargetUser);
        }

        await Mutate(async () =>
        {
            if (await access.GetCompanyAsync(companyId, cancellationToken) is not { IsActive: true })
            {
                throw Missing().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.ActiveCompanyWasNotFound);
            }

            foreach (var branch in ids)
            {
                if (await access.GetBranchAsync(companyId, branch, cancellationToken) is not { IsActive: true })
                {
                    throw Invalid().WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchIsInactiveOrBelongsToAnotherCompany);
                }
            }

            var member = await memberships.FindAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken);
            if (member is null)
            {
                await memberships.AddAsync(new(userId, companyId, BranchAccessMode.SelectedBranches), cancellationToken: cancellationToken);
            }

            // This operation cannot downgrade/promote an existing membership.
            if (member?.BranchAccessMode == BranchAccessMode.AllBranches)
            {
                return true;
            }

            var existing = (await branchMemberships.ReadOnlyListAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken))
                .Select(x => x.BranchId).ToHashSet();
            foreach (var branch in ids.Where(x => !existing.Contains(x)))
            {
                await branchMemberships.AddAsync(new(userId, companyId, branch), cancellationToken: cancellationToken);
            }

            return true;
        }, cancellationToken, userId, companyId);
    }

    /// <inheritdoc />
    public virtual async Task RevokeCompanyAccessAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default)
    {
        await Authorize(OrganizationPermissions.Access.Manage, cancellationToken, companyId);
        await Mutate(async () =>
        {
            var row = await memberships.FindAsync(x => x.UserId == userId && x.CompanyId == companyId, cancellationToken: cancellationToken);
            if (row is not null)
            {
                await memberships.DeleteAsync(row, cancellationToken: cancellationToken);
            }

            return true;
        }, cancellationToken, userId, companyId);
    }

    private Guid CurrentUserId()
    {
        if (principal.Principal?.Identities.Any(x => x.IsAuthenticated) != true ||
            !Guid.TryParse(principal.Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) || id == Guid.Empty)
        {
            throw new RamshaErrorException((RamshaResultStatus)401).WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.AuthenticationIsRequired);
        }

        return id;
    }

    /// <inheritdoc />
    public virtual Task<IReadOnlyList<OrganizationScopeCompanyInfo>> GetMyCompaniesAsync(CancellationToken cancellationToken = default)
        => access.GetAccessibleCompaniesAsync(CurrentUserId(), cancellationToken);

    /// <inheritdoc />
    public virtual Task<IReadOnlyList<OrganizationScopeBranchInfo>> GetMyBranchesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => access.GetAccessibleBranchesAsync(CurrentUserId(), companyId, cancellationToken);
}
