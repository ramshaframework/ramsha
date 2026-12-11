namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>A single physical transaction capable of covering every enlisted database.
/// Implementations must reject independent transactions, not sequentially commit them.</summary>
public interface IAtomicTransactionApi : ITransactionApi
{
    void EnsureAtomic(IReadOnlyList<IDatabaseApi> databases);
}
