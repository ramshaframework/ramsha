using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Ramsha.EntityFrameworkCore;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IPermissionAuditRepository"/>.
/// </summary>
public sealed class EFCorePermissionAuditRepository
    : EFCoreRepository<IPermissionsDbContext, PermissionAuditLog, Guid>, IPermissionAuditRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<PermissionAuditLog>> GetRecentAsync(
        Expression<Func<PermissionAuditLog, bool>> predicate,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
        => await (await GetQueryAsync()).AsNoTracking().Where(predicate).OrderByDescending(x => x.TimestampUtc).ThenByDescending(x => x.Id)
            .Skip(skip).Take(take).ToListAsync(cancellationToken);
}
