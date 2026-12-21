using LiteBus.Events.Abstractions;
using Ramsha.LocalMessaging.Abstractions;

namespace Ramsha.LocalMessaging;

/// <summary>
/// Default <see cref="ILocalBus"/> implementation backed by LiteBus <see cref="IEventMediator"/>.
/// </summary>
/// <param name="mediator">The LiteBus event mediator.</param>
public class LocalBus(IEventMediator mediator) : ILocalBus
{
    /// <inheritdoc />
    public async Task Publish<TEvent>(
        TEvent @event,
        LocalBusPublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TEvent : notnull
    {
        var settings = options is not null
            ? new EventMediationSettings
            {
                ThrowIfNoHandlerFound = options.ThrowIfNoHandler,
                Routing = new EventMediationRoutingSettings
                {
                    Tags = options.Tags
                }
            }
            : null;

        await mediator.PublishAsync(@event, settings, cancellationToken);
    }

    /// <inheritdoc />
    public async Task PublishMany<TEvent>(
        List<TEvent> events,
        LocalBusPublishOptions? options = null,
        CancellationToken cancellationToken = default)
        where TEvent : notnull
    {
        foreach (var ev in events)
        {
            await Publish(ev, options, cancellationToken);
        }
    }
}
