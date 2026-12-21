using LiteBus.Commands.Abstractions;
using LiteBus.Queries.Abstractions;
using Ramsha.LocalMessaging.Abstractions;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Default <see cref="IRamshaMediator"/> implementation backed by LiteBus command and query mediators.
/// </summary>
/// <param name="queryMediator">The LiteBus query mediator.</param>
/// <param name="commandMediator">The LiteBus command mediator.</param>
public class RamshaMediator(
    IQueryMediator queryMediator,
    ICommandMediator commandMediator) : IRamshaMediator
{
    /// <inheritdoc />
    public Task<TCommandResult> Send<TCommandResult>(
        IRamshaCommand<TCommandResult> command,
        CancellationToken cancellationToken = default)
    {
        return commandMediator.SendAsync(command, cancellationToken);
    }

    /// <inheritdoc />
    public Task<TQueryResult> Send<TQueryResult>(
        IRamshaQuery<TQueryResult> query,
        CancellationToken cancellationToken = default)
    {
        return queryMediator.QueryAsync(query, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IRamshaResult> Send(
        IRamshaQuery query,
        CancellationToken cancellationToken = default)
    {
        return queryMediator.QueryAsync(query, cancellationToken);
    }

    /// <inheritdoc />
    Task<IRamshaResult> IRamshaMediator.Send(
        IRamshaCommand command,
        CancellationToken cancellationToken)
    {
        return commandMediator.SendAsync(command, cancellationToken);
    }
}
