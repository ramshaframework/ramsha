namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// No-op <see cref="IUnitOfWorkLocalEventBus"/> implementation used when local messaging is not registered.
/// </summary>
public class NullUnitOfWorkEventBus : IUnitOfWorkLocalEventBus
{
    /// <inheritdoc />
    public Task Publish(UoWLocalEvent uoWEvent, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task PublishMany(IEnumerable<UoWLocalEvent> uoWEvents, CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }
}
