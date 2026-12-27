using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Repository contract for managing identity role aggregate roots.
/// </summary>
public interface IIdentityRoleRepository<TRole, TId> : IRepository<TRole, TId>
    where TId : IEquatable<TId>
    where TRole : RamshaIdentityRoleBase<TId>
{
    /// <summary>Persists a tracked or detached role and its claims. Custom repositories may rely on an ambient unit of work.</summary>
    /// <remarks>Detached roles must include their claims so omitted claims can be reconciled safely.</remarks>
    Task UpdateAsync(TRole role, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
