namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Indicates that a database or transaction API supports explicit rollback.
/// </summary>
public interface ISupportsRollback
{
    /// <summary>
    /// Rolls back pending changes or the active transaction.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
