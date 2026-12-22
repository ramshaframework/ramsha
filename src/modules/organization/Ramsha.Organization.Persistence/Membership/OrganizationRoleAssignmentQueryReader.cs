using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Organization.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IOrganizationRoleAssignmentQueryReader"/> using server-side UNION ALL paging.
/// </summary>
public sealed class OrganizationRoleAssignmentQueryReader(
    IDbContextProvider<IOrganizationDbContext> contexts,
    IUnitOfWorkManager work) : IOrganizationRoleAssignmentQueryReader
{
    /// <inheritdoc />
    public async Task<PagedResultDto<OrganizationRoleAssignmentDto>> QueryAsync(
        OrganizationRoleAssignmentQuery query,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken = default)
    {
        using var unit = work.Begin(new());
        var db = await contexts.GetDbContextAsync();
        var companies = db.RoleCompanyAssignments.AsNoTracking().Where(x => !query.BranchId.HasValue &&
            (!query.UserId.HasValue || x.UserId == query.UserId.Value) &&
            (!query.CompanyId.HasValue || x.CompanyId == query.CompanyId.Value) &&
            (!query.RoleId.HasValue || x.RoleId == query.RoleId.Value) &&
            (!query.IsActive.HasValue || x.IsActive == query.IsActive.Value) &&
            (query.IncludeExpired || x.ExpiresAtUtc == null || x.ExpiresAtUtc > utcNow));
        var branches = db.RoleBranchAssignments.AsNoTracking().Where(x => (query.BranchId.HasValue || query.IncludeBranchAssignments) &&
            (!query.BranchId.HasValue || x.BranchId == query.BranchId.Value) &&
            (!query.UserId.HasValue || x.UserId == query.UserId.Value) &&
            (!query.CompanyId.HasValue || x.CompanyId == query.CompanyId.Value) &&
            (!query.RoleId.HasValue || x.RoleId == query.RoleId.Value) &&
            (!query.IsActive.HasValue || x.IsActive == query.IsActive.Value) &&
            (query.IncludeExpired || x.ExpiresAtUtc == null || x.ExpiresAtUtc > utcNow));
        // Identical scalar projections make Concat a server-side UNION ALL before count/order/page.
        var rows = companies.Select(x => new { x.Id, x.UserId, x.RoleId, x.CompanyId, BranchId = (Guid?)null, x.IsActive, x.ExpiresAtUtc })
            .Concat(branches.Select(x => new { x.Id, x.UserId, x.RoleId, x.CompanyId, BranchId = (Guid?)x.BranchId, x.IsActive, x.ExpiresAtUtc }));
        var page = Math.Clamp(query.PageNumber, 1, int.MaxValue / 100);
        var size = Math.Clamp(query.PageSize, 1, 100);
        var count = await rows.CountAsync(cancellationToken);
        var items = await rows.OrderBy(x => x.CompanyId).ThenBy(x => x.UserId).ThenBy(x => x.BranchId).ThenBy(x => x.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new OrganizationRoleAssignmentDto(x.Id, x.UserId, x.RoleId, x.CompanyId, x.BranchId, x.IsActive, x.ExpiresAtUtc))
            .ToArrayAsync(cancellationToken);
        await unit.CompleteAsync(cancellationToken);
        return new(count, page, size, items);
    }
}
