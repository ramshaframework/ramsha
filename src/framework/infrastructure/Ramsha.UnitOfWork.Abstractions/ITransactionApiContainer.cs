namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Stores and resolves <see cref="ITransactionApi"/> instances associated with a unit of work.
/// </summary>
public interface ITransactionApiContainer
{
    /// <summary>
    /// Finds a previously registered transaction API by key, or returns <see langword="null"/>.
    /// </summary>
    /// <param name="key">The unique key identifying the transaction API.</param>
    ITransactionApi? FindTransactionApi(string key);

    /// <summary>
    /// Registers a transaction API under the specified key.
    /// </summary>
    /// <param name="key">The unique key identifying the transaction API.</param>
    /// <param name="api">The transaction API instance to register.</param>
    void AddTransactionApi(string key, ITransactionApi api);

    /// <summary>
    /// Retrieves the transaction API registered for <paramref name="key"/>,
    /// or creates and registers one using <paramref name="factory"/>.
    /// </summary>
    /// <param name="key">The unique key identifying the transaction API.</param>
    /// <param name="factory">Factory invoked when no API is registered for <paramref name="key"/>.</param>
    ITransactionApi GetOrAddTransactionApi(string key, Func<ITransactionApi> factory);
}
