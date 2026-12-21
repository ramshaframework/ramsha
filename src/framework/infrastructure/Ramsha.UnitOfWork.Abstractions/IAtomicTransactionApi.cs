namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// A single physical transaction capable of covering every enlisted database.
/// Implementations must reject independent transactions, not sequentially commit them.
/// </summary>
public interface IAtomicTransactionApi : ITransactionApi
{
    /// <summary>
    /// Validates that all enlisted <paramref name="databases"/> share this single physical transaction.
    /// </summary>
    /// <param name="databases">The active database APIs enlisted in the unit of work.</param>
    void EnsureAtomic(IReadOnlyList<IDatabaseApi> databases);
}
