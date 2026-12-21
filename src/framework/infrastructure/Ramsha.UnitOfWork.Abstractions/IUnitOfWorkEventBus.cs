namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Publishes local events enqueued on a unit of work during completion.
/// </summary>
public interface IUnitOfWorkLocalEventBus
{
    /// <summary>
    /// Publishes a single unit-of-work local event.
    /// </summary>
    /// <param name="uoWEvent">The local event envelope to publish.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task Publish(UoWLocalEvent uoWEvent, CancellationToken cancellationToken = default);

    /// <summary>
    /// Publishes a sequence of unit-of-work local events.
    /// </summary>
    /// <param name="uoWEvents">The local event envelopes to publish.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task PublishMany(IEnumerable<UoWLocalEvent> uoWEvents, CancellationToken cancellationToken = default);
}
