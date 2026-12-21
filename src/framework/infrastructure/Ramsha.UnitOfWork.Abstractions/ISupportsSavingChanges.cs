namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Indicates that a database API can flush pending changes before transaction commit.
/// </summary>
public interface ISupportsSavingChanges
{
    /// <summary>
    /// Persists pending changes to the underlying store.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
