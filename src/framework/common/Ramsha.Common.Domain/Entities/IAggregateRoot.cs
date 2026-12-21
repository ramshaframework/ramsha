namespace Ramsha.Common.Domain;

/// <summary>
/// Contract for entities that buffer local domain events until persistence completes.
/// </summary>
public interface IHasDomainEvent
{
    /// <summary>Gets the queued domain event records.</summary>
    IReadOnlyList<DomainEventRecord> GetEvents();

    /// <summary>Removes all queued domain event records.</summary>
    void ClearEvents();
}

/// <summary>
/// Wrapper around a domain event payload raised by an aggregate root.
/// </summary>
public class DomainEventRecord
{
    /// <summary>
    /// Initializes a new instance of <see cref="DomainEventRecord"/>.
    /// </summary>
    public DomainEventRecord(object data)
    {
        Data = data;
    }

    /// <summary>Gets the domain event payload object.</summary>
    public object Data { get; init; } = default!;
}

/// <summary>
/// Marker contract for aggregate roots with a typed primary key and domain event support.
/// </summary>
/// <typeparam name="TId">The aggregate root identifier type.</typeparam>
public interface IAggregateRoot<TId> : IEntity<TId>, IHasDomainEvent
    where TId : IEquatable<TId>
{
}

/// <summary>
/// Base class for aggregate roots supporting queued domain events.
/// </summary>
/// <typeparam name="TId">The aggregate root identifier type.</typeparam>
public abstract class AggregateRoot<TId> : Entity<TId>, IAggregateRoot<TId>
    where TId : IEquatable<TId>
{
    private readonly List<DomainEventRecord> _events = [];

    /// <inheritdoc />
    public IReadOnlyList<DomainEventRecord> GetEvents()
    {
        return _events;
    }

    /// <summary>Queues a domain event to be dispatched when the unit of work commits.</summary>
    public void RaiseEvent<T>(T eventData)
        where T : notnull
    {
        DomainEventRecord eventRecord = new(eventData);
        _events.Add(eventRecord);
    }

    /// <inheritdoc />
    public void ClearEvents()
    {
        _events.Clear();
    }

    /// <summary>Initializes a new instance of <see cref="AggregateRoot{TId}"/>.</summary>
    public AggregateRoot()
    {
    }

    /// <summary>Initializes a new instance of <see cref="AggregateRoot{TId}"/> with an initial identifier.</summary>
    public AggregateRoot(TId id)
    {
        Id = id;
    }
}
