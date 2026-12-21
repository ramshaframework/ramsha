namespace Ramsha.LocalMessaging.Abstractions;

/// <summary>
/// Options controlling how events are routed and validated when published on <see cref="ILocalBus"/>.
/// </summary>
public class LocalBusPublishOptions
{
    /// <summary>
    /// Gets or sets routing tags used to filter which event handlers receive the event.
    /// </summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether publishing should throw if no handler is registered for the event.
    /// </summary>
    public bool ThrowIfNoHandler { get; set; }
}

/// <summary>
/// Publishes in-process events to registered <see cref="ILocalEventHandler{TEvent}"/> implementations.
/// </summary>
public interface ILocalBus
{
    /// <summary>
    /// Publishes a single event to all matching local event handlers.
    /// </summary>
    /// <typeparam name="TEvent">The type of event being published.</typeparam>
    /// <param name="event">The event instance to publish.</param>
    /// <param name="options">Optional routing and behavior settings.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task Publish<TEvent>(
        TEvent @event,
        LocalBusPublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TEvent : notnull;

    /// <summary>
    /// Publishes a batch of events sequentially to matching local event handlers.
    /// </summary>
    /// <typeparam name="TEvent">The type of events being published.</typeparam>
    /// <param name="events">The event instances to publish.</param>
    /// <param name="options">Optional routing and behavior settings.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task PublishMany<TEvent>(
        List<TEvent> events,
        LocalBusPublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TEvent : notnull;
}
