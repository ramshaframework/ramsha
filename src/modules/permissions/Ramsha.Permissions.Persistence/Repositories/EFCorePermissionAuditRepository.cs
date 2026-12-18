using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Persistence;

public sealed class EFCorePermissionAuditRepository : EFCoreRepository<IPermissionsDbContext, PermissionAuditLog, Guid>, IPermissionAuditRepository
{
    public async Task<IReadOnlyList<PermissionAuditLog>> GetRecentAsync(Expression<Func<PermissionAuditLog, bool>> predicate,
        int skip, int take, CancellationToken cancellationToken = default)
        => await (await GetQueryAsync()).AsNoTracking().Where(predicate).OrderByDescending(x => x.TimestampUtc).ThenByDescending(x => x.Id)
            .Skip(skip).Take(take).ToListAsync(cancellationToken);
}
