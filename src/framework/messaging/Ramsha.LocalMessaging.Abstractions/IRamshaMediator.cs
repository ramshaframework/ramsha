namespace Ramsha.LocalMessaging.Abstractions;

/// <summary>
/// Dispatches Ramsha commands and queries to their registered in-process handlers.
/// </summary>
public interface IRamshaMediator
{
    /// <summary>
    /// Sends a query and returns its typed result.
    /// </summary>
    /// <typeparam name="TQueryResult">The expected query result type.</typeparam>
    /// <param name="query">The query message to dispatch.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result returned by the query handler.</returns>
    Task<TQueryResult> Send<TQueryResult>(
        IRamshaQuery<TQueryResult> query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a query that returns an <see cref="IRamshaResult"/>.
    /// </summary>
    /// <param name="query">The query message to dispatch.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result returned by the query handler.</returns>
    Task<IRamshaResult> Send(
        IRamshaQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a command that returns an <see cref="IRamshaResult"/>.
    /// </summary>
    /// <param name="command">The command message to dispatch.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result returned by the command handler.</returns>
    Task<IRamshaResult> Send(
        IRamshaCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a command and returns its typed result.
    /// </summary>
    /// <typeparam name="TCommandResult">The expected command result type.</typeparam>
    /// <param name="command">The command message to dispatch.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The result returned by the command handler.</returns>
    Task<TCommandResult> Send<TCommandResult>(
        IRamshaCommand<TCommandResult> command,
        CancellationToken cancellationToken = default);
}
