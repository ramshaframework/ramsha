using LiteBus.Events.Abstractions;

namespace Ramsha.LocalMessaging.Abstractions;

/// <summary>
/// Defines a handler for in-process events of type <typeparamref name="TEvent"/>.
/// </summary>
/// <typeparam name="TEvent">The event type handled by this instance.</typeparam>
public interface ILocalEventHandler<TEvent> : IEventHandler<TEvent>
    where TEvent : notnull
{
}

/// <summary>
/// Base class for in-process event handlers.
/// </summary>
/// <typeparam name="TEvent">The event type handled by this instance.</typeparam>
public abstract class LocalEventHandler<TEvent> : ILocalEventHandler<TEvent>
    where TEvent : notnull
{
    /// <inheritdoc />
    public abstract Task HandleAsync(TEvent message, CancellationToken cancellationToken = default);
}
