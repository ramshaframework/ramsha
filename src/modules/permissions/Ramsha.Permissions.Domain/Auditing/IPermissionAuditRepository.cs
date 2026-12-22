using System.Linq.Expressions;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Repository contract for persisting and querying <see cref="PermissionAuditLog"/> records.
/// </summary>
public interface IPermissionAuditRepository : IRepository<PermissionAuditLog, Guid>
{
    /// <summary>Returns the most recent audit log rows matching <paramref name="predicate"/>.</summary>
    Task<IReadOnlyList<PermissionAuditLog>> GetRecentAsync(
        Expression<Func<PermissionAuditLog, bool>> predicate,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}

/// <summary>Represents a committed batch of permission assignment changes.</summary>
public sealed record PermissionGrantChange(string ProviderName, string ProviderKey, IReadOnlyList<PermissionInput> Changes);

/// <summary>Observer invoked after a permission grant mutation transaction commits.</summary>
public interface IPermissionGrantChangeHandler
{
    /// <summary>Handles cache invalidation, revision bumps, and auditing after commit.</summary>
    Task OnCommittedAsync(PermissionGrantChange change, CancellationToken cancellationToken = default);
}
