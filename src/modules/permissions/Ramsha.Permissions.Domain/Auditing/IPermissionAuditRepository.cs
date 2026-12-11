using System.Linq.Expressions;
using Ramsha.Common.Domain;
namespace Ramsha.Permissions.Domain;
public interface IPermissionAuditRepository : IRepository<PermissionAuditLog, Guid>
{
    Task<IReadOnlyList<PermissionAuditLog>> GetRecentAsync(Expression<Func<PermissionAuditLog, bool>> predicate,
        int skip, int take, CancellationToken cancellationToken = default);
}
public sealed record PermissionGrantChange(string ProviderName, string ProviderKey, IReadOnlyList<Ramsha.Permissions.Shared.PermissionInput> Changes);
public interface IPermissionGrantChangeHandler
{
    Task OnCommittedAsync(PermissionGrantChange change, CancellationToken cancellationToken = default);
}
