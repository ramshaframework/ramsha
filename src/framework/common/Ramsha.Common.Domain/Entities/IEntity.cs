namespace Ramsha.Common.Domain;

/// <summary>
/// Exposes an untyped identifier accessor.
/// </summary>
public interface IHasId
{
    /// <summary>Returns the entity identifier as an object.</summary>
    object GetId();
}

/// <summary>
/// Exposes a strongly typed identifier property.
/// </summary>
/// <typeparam name="TId">The identifier type.</typeparam>
public interface IHasId<TId> : IHasId
    where TId : IEquatable<TId>
{
    /// <summary>Gets the identifier value.</summary>
    TId Id { get; }
}

/// <summary>
/// Base contract for all domain entities.
/// </summary>
public interface IEntity
{
    /// <summary>Returns the entity identifier as an object.</summary>
    object GetId();
}

/// <summary>
/// Contract for domain entities with a strongly typed single primary key.
/// </summary>
/// <typeparam name="TId">The primary key type.</typeparam>
public interface IEntity<TId> : IEntity, IHasId<TId>
    where TId : IEquatable<TId>
{
}

/// <summary>
/// Base class for entities without a single strongly typed primary key.
/// </summary>
public abstract class Entity : IEntity
{
    /// <inheritdoc />
    public abstract object GetId();
}

/// <summary>
/// Base class for entities with a strongly typed primary key.
/// </summary>
/// <typeparam name="TId">The primary key type.</typeparam>
public abstract class Entity<TId> : IEntity<TId>
    where TId : IEquatable<TId>
{
    /// <summary>Gets or sets the entity primary key.</summary>
    public TId Id { get; set; }

    /// <summary>Initializes a new instance of <see cref="Entity{TId}"/>.</summary>
    protected Entity()
    {
    }

    /// <summary>Initializes a new instance of <see cref="Entity{TId}"/> with the given identifier.</summary>
    protected Entity(TId id)
    {
        Id = id;
    }

    /// <inheritdoc />
    public object GetId() => Id;
}
