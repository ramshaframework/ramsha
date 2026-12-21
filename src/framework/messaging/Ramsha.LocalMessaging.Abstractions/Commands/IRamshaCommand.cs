using LiteBus.Commands.Abstractions;

namespace Ramsha.LocalMessaging.Abstractions;

/// <summary>
/// Marker interface for commands that return an <see cref="IRamshaResult"/>.
/// </summary>
public interface IRamshaCommand : IRamshaCommand<IRamshaResult>
{
}

/// <summary>
/// Marker interface for commands that return a typed result.
/// </summary>
/// <typeparam name="TResult">The result type produced when the command is handled.</typeparam>
public interface IRamshaCommand<TResult> : ICommand<TResult>, IRamshaRequest
{
}
