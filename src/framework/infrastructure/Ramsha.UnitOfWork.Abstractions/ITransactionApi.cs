namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Represents a transaction enlisted in a unit of work.
/// </summary>
public interface ITransactionApi : IDisposable
{
    /// <summary>
    /// Commits the underlying transaction.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task CommitAsync(CancellationToken cancellationToken = default);
}
