using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Organization.Application;

public class CompanyMembershipQueryService(ICompanyMembershipReader reader,
    IRepository<Company> companies, IRepository<UserCompanyAccess> memberships,
    IRepository<UserBranchAccess> branchAccess, IRepository<GlobalOrganizationAccess> global,
    IRepository<Branch> branches, IRepository<RoleCompanyAssignment> companyRoles,
    IRepository<RoleBranchAssignment> branchRoles, IUserFinder<Guid> users, IRoleFinder<Guid> roles,
    IOrganizationManagementAuthorizer authorizer) : ICompanyMembershipQueryService
{
    public virtual async Task<IReadOnlyList<CompanyMemberUserDto>> SearchUsersAsync(Guid companyId, string? search = null,
        int take = 25, CancellationToken cancellationToken = default)
    {
        await authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage, companyId, cancellationToken: cancellationToken);
        if (take is < 1 or > 100 || search?.Length > 250) throw InvalidQuery();
        await RequireCompany(companyId, cancellationToken);
        return (await users.SearchAsync(search?.Trim(), take, cancellationToken)).Select(MapUser).ToArray();
    }

    public virtual async Task<IReadOnlyList<CompanyMemberBranchDto>> GetBranchesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        await authorizer.AuthorizeAsync(OrganizationPermissions.Access.Default, companyId, cancellationToken: cancellationToken);
        await RequireCompany(companyId, cancellationToken);
        return (await branches.ReadOnlyListAsync(x => x.CompanyId == companyId, cancellationToken: cancellationToken))
            .OrderBy(x => x.Code).Select(x => new CompanyMemberBranchDto(x.Id, x.Code, x.DisplayName, x.IsActive)).ToArray();
    }

    public virtual async Task<CompanyMemberPageDto> GetMembersAsync(Guid companyId, CompanyMemberQuery query, CancellationToken cancellationToken = default)
    {
        await AuthorizeRead(companyId, cancellationToken);
        ArgumentNullException.ThrowIfNull(query);
        if (query.PageNumber < 1 || query.PageSize is < 1 or > 100 ||
            (long)(query.PageNumber - 1) * query.PageSize > int.MaxValue ||
            query.UserId == Guid.Empty || query.RoleId == Guid.Empty || query.BranchId == Guid.Empty ||
            query.IncludeUsersWithoutMembership && !query.RoleId.HasValue)
            throw InvalidQuery();
        await RequireCompany(companyId, cancellationToken);
        if (query.BranchId.HasValue && !await branches.AnyAsync(x => x.CompanyId == companyId && x.Id == query.BranchId.Value, cancellationToken))
            throw new RamshaErrorException(RamshaResultStatus.NotFound)
                .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.BranchWasNotFound);
        var page = await reader.GetPageAsync(companyId, query, cancellationToken);
        var items = await ReadMembers(companyId, page.UserIds, cancellationToken);
        return new(page.TotalCount, query.PageNumber, query.PageSize, items);
    }

    public virtual async Task<CompanyMemberDto> GetMemberAsync(Guid companyId, Guid userId, CancellationToken cancellationToken = default)
    {
        await AuthorizeRead(companyId, cancellationToken);
        await RequireCompany(companyId, cancellationToken);
        if (userId == Guid.Empty || !await users.ExistsAsync(userId, cancellationToken))
            throw new RamshaErrorException(RamshaResultStatus.NotFound)
                .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.UserWasNotFound);
        return (await ReadMembers(companyId, [userId], cancellationToken)).Single();
    }

    private async Task AuthorizeRead(Guid companyId, CancellationToken ct)
    {
        // Access and role visibility are both required: neither capability silently implies the other.
        await authorizer.AuthorizeAsync(OrganizationPermissions.Access.Default, companyId, cancellationToken: ct);
        await authorizer.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Default, companyId, cancellationToken: ct);
    }

    private async Task RequireCompany(Guid id, CancellationToken ct)
    {
        if (!await companies.AnyAsync(x => x.Id == id, ct))
            throw new RamshaErrorException(RamshaResultStatus.NotFound)
                .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.CompanyWasNotFound);
    }

    private async Task<IReadOnlyList<CompanyMemberDto>> ReadMembers(Guid companyId, IReadOnlyList<Guid> userIds, CancellationToken ct)
    {
        if (userIds.Count == 0) return [];
        var ids = userIds.ToArray();
        // Sequential, bounded bulk reads: safe with a single scoped DbContext, independent of page size.
        var members = await memberships.ReadOnlyListAsync(x => x.CompanyId == companyId && ids.Contains(x.UserId), cancellationToken: ct);
        var accessRows = await branchAccess.ReadOnlyListAsync(x => x.CompanyId == companyId && ids.Contains(x.UserId), cancellationToken: ct);
        var globalRows = await global.ReadOnlyListAsync(x => ids.Contains(x.UserId), cancellationToken: ct);
        var companyRows = await companyRoles.ReadOnlyListAsync(x => x.CompanyId == companyId && ids.Contains(x.UserId), cancellationToken: ct);
        var branchRows = await branchRoles.ReadOnlyListAsync(x => x.CompanyId == companyId && ids.Contains(x.UserId), cancellationToken: ct);
        var roleIds = companyRows.Select(x => x.RoleId).Concat(branchRows.Select(x => x.RoleId)).Distinct().ToArray();
        var roleNames = (await roles.FindByIdsAsync(roleIds, ct)).ToDictionary(x => x.Id, x => x.Name);
        var userInfo = (await users.FindByIdsAsync(ids, ct)).ToDictionary(x => x.Id, MapUser);
        var branchIds = accessRows.Select(x => x.BranchId).Distinct().ToArray();
        var branchInfo = (await branches.ReadOnlyListAsync(x => x.CompanyId == companyId && branchIds.Contains(x.Id), cancellationToken: ct))
            .ToDictionary(x => x.Id);
        var byMember = members.ToDictionary(x => x.UserId);
        var byAccess = accessRows.ToLookup(x => x.UserId);
        var byCompanyRole = companyRows.ToLookup(x => x.UserId);
        var byBranchRole = branchRows.ToLookup(x => x.UserId);
        var globalIds = globalRows.Select(x => x.UserId).ToHashSet();
        return ids.Select(id =>
        {
            byMember.TryGetValue(id, out var member);
            var assigned = byCompanyRole[id].Select(x => new OrganizationRoleAssignmentDto(x.Id, x.UserId, x.RoleId, x.CompanyId, null, x.IsActive, x.ExpiresAtUtc))
                .Concat(byBranchRole[id].Select(x => new OrganizationRoleAssignmentDto(x.Id, x.UserId, x.RoleId, x.CompanyId, x.BranchId, x.IsActive, x.ExpiresAtUtc)))
                .OrderBy(x => x.BranchId).ThenBy(x => x.RoleId)
                .Select(x => new CompanyMemberRoleDto(x, roleNames.GetValueOrDefault(x.RoleId))).ToArray();
            var selected = byAccess[id].Where(x => branchInfo.ContainsKey(x.BranchId))
                .Select(x => branchInfo[x.BranchId]).OrderBy(x => x.Code)
                .Select(x => new CompanyMemberBranchDto(x.Id, x.Code, x.DisplayName, x.IsActive)).ToArray();
            return new CompanyMemberDto(companyId, id, userInfo.GetValueOrDefault(id), member is not null,
                globalIds.Contains(id), member?.BranchAccessMode, selected, assigned);
        }).ToArray();
    }

    private static CompanyMemberUserDto MapUser(UserInfo<Guid> user)
        => new(user.Id, user.UserName, user.Email, user.IsLockedOut);

    private static RamshaErrorException InvalidQuery() => new RamshaErrorException(RamshaResultStatus.Invalid)
        .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidMembershipQuery);
}
