using LiteBus.Commands.Abstractions;
using Ramsha.LocalMessaging.Abstractions;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Defines a handler for commands returning <typeparamref name="TResult"/>.
/// </summary>
/// <typeparam name="TCommand">The command type handled by this instance.</typeparam>
/// <typeparam name="TResult">The result type produced when the command is handled.</typeparam>
public interface IRamshaCommandHandler<TCommand, TResult> : ICommandHandler<TCommand, TResult>, IRamshaRequestHandler
    where TCommand : IRamshaCommand<TResult>
{
}

/// <summary>
/// Defines a handler for commands returning an <see cref="IRamshaResult"/>.
/// </summary>
/// <typeparam name="TCommand">The command type handled by this instance.</typeparam>
public interface IRamshaCommandHandler<TCommand> : ICommandHandler<TCommand, IRamshaResult>, IRamshaRequestHandler
    where TCommand : IRamshaCommand
{
}
