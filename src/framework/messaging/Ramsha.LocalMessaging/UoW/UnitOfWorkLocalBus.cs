using Ramsha.LocalMessaging.Abstractions;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Adapts <see cref="ILocalBus"/> to <see cref="IUnitOfWorkLocalEventBus"/>
/// for publishing unit-of-work-scoped local events.
/// </summary>
/// <param name="localBus">The underlying local event bus.</param>
public class UnitOfWorkLocalBus(ILocalBus localBus) : IUnitOfWorkLocalEventBus
{
    /// <inheritdoc />
    public async Task Publish(
        UoWLocalEvent uoWEvent,
        CancellationToken cancellationToken = default)
    {
        await localBus.Publish(uoWEvent.Data, null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task PublishMany(
        IEnumerable<UoWLocalEvent> uoWEvents,
        CancellationToken cancellationToken = default)
    {
        foreach (var ev in uoWEvents)
        {
            await Publish(ev, cancellationToken);
        }
    }
}
