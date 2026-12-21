namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Represents a <see cref="ITransactionApi"/> that supports explicit asynchronous rollback.
/// </summary>
public interface ISupportsRollbackTransaction : ITransactionApi
{
    /// <summary>
    /// Rolls back the underlying transaction.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
