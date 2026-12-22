using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Application;

/// <summary>
/// Trusted aggregate reads; OrganizationAccessService authorizes before entering this component.
/// </summary>
public sealed class OrganizationAccessQueryService(
    IRepository<GlobalOrganizationAccess> global,
    IRepository<UserCompanyAccess> memberships,
    IRepository<UserBranchAccess> branchAccess,
    IRepository<RoleCompanyAssignment> companyRoles,
    IRepository<RoleBranchAssignment> branchRoles,
    IRepository<Company> companies,
    IRepository<Branch> branches,
    IUserFinder<Guid> users,
    OrganizationAssignmentEnricher enricher)
{
    /// <summary>Returns a paged list of user organization access summaries.</summary>
    public async Task<PagedResultDto<UserOrganizationAccessSummaryDto>> GetUsersAsync(UserOrganizationAccessQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        Guid[]? included = null, excluded = null;
        // Only candidate IDs cross the module boundary. Identity applies search, count and paging
        // on its own database; no per-company requests, 200-user search cap or in-memory user paging.
        if (query.CompanyId.HasValue)
        {
            included = (await memberships.ReadOnlyListAsync<UserIdRow>(
                b => b.Where(x => x.CompanyId == query.CompanyId.Value).Select(x => new UserIdRow(x.UserId)),
                ct)).Select(x => x.Id).Distinct().ToArray();
        }

        if (query.HasGlobalAccess.HasValue)
        {
            var globals = (await global.ReadOnlyListAsync<UserIdRow>(
                b => b.Select(x => new UserIdRow(x.UserId)),
                ct)).Select(x => x.Id).Distinct().ToArray();
            if (query.HasGlobalAccess.Value)
            {
                included = included is null ? globals : included.Intersect(globals).ToArray();
            }
            else
            {
                excluded = globals;
            }
        }

        var page = await users.QueryAsync(query.Search, included, excluded, query.PageNumber, query.PageSize, ct);
        if (page.Items.Count == 0)
        {
            return new(page.TotalCount, page.PageNumber, page.PageSize, []);
        }

        var ids = page.Items.Select(x => x.Id).ToArray();
        var state = await ReadState(ids, ct);
        var now = DateTimeOffset.UtcNow;
        var items = page.Items.Select(user =>
        {
            var memberRows = state.Members[user.Id].ToArray();
            var roleRows = state.Roles[user.Id].ToArray();
            var hasGlobal = state.Global.Contains(user.Id);
            return new UserOrganizationAccessSummaryDto(
                user.Id,
                user.UserName ?? "",
                user.Email,
                user.IsLockedOut,
                hasGlobal,
                memberRows.Length,
                roleRows.Count(x => x.IsActive && (!x.ExpiresAtUtc.HasValue || x.ExpiresAtUtc.Value > now)),
                OrganizationAccessVersion.ForUser(hasGlobal, memberRows, state.Branches[user.Id], roleRows));
        }).ToArray();

        return new(page.TotalCount, page.PageNumber, page.PageSize, items);
    }

    /// <summary>Returns detailed global, company, branch, and role access information for a user.</summary>
    public async Task<UserOrganizationAccessDetailDto> GetUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindAsync(userId, ct) ?? throw new RamshaErrorException(RamshaResultStatus.NotFound)
            .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.UserWasNotFound);
        var state = await ReadState([userId], ct);
        var memberRows = state.Members[userId].ToArray();
        var branchRows = state.Branches[userId].ToArray();
        var roleRows = state.Roles[userId].OrderBy(x => x.CompanyId).ThenBy(x => x.BranchId).ThenBy(x => x.Id).ToArray();
        var companyIds = memberRows.Select(x => x.CompanyId).Distinct().ToArray();
        var companyInfo = (await companies.ReadOnlyListAsync(x => companyIds.Contains(x.Id), cancellationToken: ct)).ToDictionary(x => x.Id);
        var branchIds = branchRows.Select(x => x.BranchId).Distinct().ToArray();
        var branchInfo = (await branches.ReadOnlyListAsync(x => branchIds.Contains(x.Id), cancellationToken: ct))
            .ToDictionary(x => (x.CompanyId, x.Id));
        var enriched = await enricher.EnrichAsync(roleRows, DateTimeOffset.UtcNow, false, ct);
        var companyDtos = memberRows.Where(x => companyInfo.ContainsKey(x.CompanyId)).OrderBy(x => companyInfo[x.CompanyId].Code)
            .ThenBy(x => x.CompanyId).Select(member =>
            {
                var company = companyInfo[member.CompanyId];
                var selected = branchRows.Where(x => x.CompanyId == company.Id && branchInfo.ContainsKey((x.CompanyId, x.BranchId)))
                    .Select(x => branchInfo[(x.CompanyId, x.BranchId)]).OrderBy(x => x.Code).ThenBy(x => x.Id)
                    .Select(x => new CompanyMemberBranchDto(x.Id, x.Code, x.DisplayName, x.IsActive)).ToArray();
                return new UserOrganizationCompanyDto(company.Id, company.Code, company.DisplayName, company.IsActive, member.BranchAccessMode, selected);
            }).ToArray();
        var hasGlobal = state.Global.Contains(userId);
        return new(
            user.Id,
            user.UserName ?? "",
            user.Email,
            user.IsLockedOut,
            hasGlobal,
            OrganizationAccessVersion.ForUser(hasGlobal, memberRows, branchRows, roleRows),
            companyDtos,
            enriched.Select(x => new UserOrganizationScopedRoleDto(
                x.Id,
                x.UserId,
                x.RoleId,
                x.RoleName,
                x.CompanyId,
                x.CompanyCode,
                x.CompanyDisplayName,
                x.BranchId,
                x.BranchCode,
                x.BranchDisplayName,
                x.IsActive,
                x.ExpiresAtUtc)).ToArray());
    }

    private sealed record UserIdRow(Guid Id);
    private sealed record State(
        ILookup<Guid, UserCompanyAccess> Members,
        ILookup<Guid, UserBranchAccess> Branches,
        HashSet<Guid> Global,
        ILookup<Guid, OrganizationRoleAssignmentDto> Roles);

    private async Task<State> ReadState(Guid[] ids, CancellationToken ct)
    {
        var members = await memberships.ReadOnlyListAsync(x => ids.Contains(x.UserId), cancellationToken: ct);
        var selected = await branchAccess.ReadOnlyListAsync(x => ids.Contains(x.UserId), cancellationToken: ct);
        var globals = await global.ReadOnlyListAsync(x => ids.Contains(x.UserId), cancellationToken: ct);
        var companyRows = await companyRoles.ReadOnlyListAsync(x => ids.Contains(x.UserId), cancellationToken: ct);
        var branchRows = await branchRoles.ReadOnlyListAsync(x => ids.Contains(x.UserId), cancellationToken: ct);
        var roles = companyRows.Select(x => new OrganizationRoleAssignmentDto(x.Id, x.UserId, x.RoleId, x.CompanyId, null, x.IsActive, x.ExpiresAtUtc))
            .Concat(branchRows.Select(x => new OrganizationRoleAssignmentDto(x.Id, x.UserId, x.RoleId, x.CompanyId, x.BranchId, x.IsActive, x.ExpiresAtUtc)));
        return new(members.ToLookup(x => x.UserId), selected.ToLookup(x => x.UserId), globals.Select(x => x.UserId).ToHashSet(), roles.ToLookup(x => x.UserId));
    }
}
