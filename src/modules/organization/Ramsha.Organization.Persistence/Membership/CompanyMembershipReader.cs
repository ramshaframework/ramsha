using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Persistence;

/// <summary>
/// EF Core implementation of <see cref="ICompanyMembershipReader"/> performing database-side filtering and paging.
/// </summary>
public sealed class CompanyMembershipReader(
    IDbContextProvider<IOrganizationDbContext> contexts,
    IUnitOfWorkManager work) : ICompanyMembershipReader
{
    /// <inheritdoc />
    public async Task<CompanyMemberIdPage> GetPageAsync(Guid companyId, CompanyMemberQuery query, CancellationToken cancellationToken = default)
    {
        using var unit = work.Begin(new UnitOfWorkOptions());
        var db = await contexts.GetDbContextAsync();
        var members = db.UserCompanyAccesses.AsNoTracking().Where(x => x.CompanyId == companyId);
        if (query.BranchId.HasValue && !query.RoleId.HasValue)
        {
            var branchId = query.BranchId.Value;
            members = members.Where(x => x.BranchAccessMode == BranchAccessMode.AllBranches ||
                db.UserBranchAccesses.Any(b => b.CompanyId == companyId && b.UserId == x.UserId && b.BranchId == branchId));
        }

        IQueryable<Guid> candidates = members.Select(x => x.UserId);
        if (query.RoleId.HasValue)
        {
            var roleId = query.RoleId.Value;
            var roleUsers = query.BranchId.HasValue
                ? db.RoleBranchAssignments.Where(r => r.CompanyId == companyId && r.RoleId == roleId && r.BranchId == query.BranchId.Value).Select(r => r.UserId)
                : db.RoleCompanyAssignments.Where(r => r.CompanyId == companyId && r.RoleId == roleId).Select(r => r.UserId);
            candidates = query.IncludeUsersWithoutMembership ? roleUsers : candidates.Where(id => roleUsers.Contains(id));
        }

        if (query.UserId.HasValue)
        {
            candidates = candidates.Where(id => id == query.UserId.Value);
        }

        candidates = candidates.Distinct();
        var count = await candidates.CountAsync(cancellationToken);
        var ids = await candidates.OrderBy(id => id).Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize).ToArrayAsync(cancellationToken);
        await unit.CompleteAsync(cancellationToken);
        return new(count, ids);
    }
}
