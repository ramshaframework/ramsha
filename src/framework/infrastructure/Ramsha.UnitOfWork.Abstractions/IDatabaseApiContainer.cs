namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Stores and resolves <see cref="IDatabaseApi"/> instances associated with a unit of work.
/// </summary>
public interface IDatabaseApiContainer
{
    /// <summary>
    /// Finds a previously registered database API by key, or returns <see langword="null"/>.
    /// </summary>
    /// <param name="key">The unique key identifying the database API.</param>
    IDatabaseApi? FindDatabaseApi(string key);

    /// <summary>
    /// Registers a database API under the specified key.
    /// </summary>
    /// <param name="key">The unique key identifying the database API.</param>
    /// <param name="api">The database API instance to register.</param>
    void AddDatabaseApi(string key, IDatabaseApi api);

    /// <summary>
    /// Retrieves the database API registered for <paramref name="key"/>,
    /// or creates and registers one using <paramref name="factory"/>.
    /// </summary>
    /// <param name="key">The unique key identifying the database API.</param>
    /// <param name="factory">Factory invoked when no API is registered for <paramref name="key"/>.</param>
    IDatabaseApi GetOrAddDatabaseApi(string key, Func<IDatabaseApi> factory);

    /// <summary>
    /// Gets the service provider scoped to this container's unit of work.
    /// </summary>
    IServiceProvider ServiceProvider { get; }
}
