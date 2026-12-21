using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Internal;
using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Contract implemented by Ramsha EF Core DbContexts participating in unit-of-work initialization.
/// </summary>
public interface IRamshaEFDbContext : IRamshaDbContext, IEFDbContext
{
    /// <summary>
    /// Gets or sets the property-injected service provider for resolving filters and options.
    /// </summary>
    IServiceProvider ServiceProvider { get; set; }

    /// <summary>
    /// Initializes the DbContext for the enclosing unit of work (for example, applying command timeout).
    /// </summary>
    /// <param name="initContext">Initialization metadata containing the active unit of work.</param>
    void Init(EfDbContextInitContext initContext);
}

/// <summary>
/// Abstraction mirroring the core EF Core <see cref="DbContext"/> surface for repositories and unit-of-work providers.
/// </summary>
public interface IEFDbContext : IInfrastructure<IServiceProvider>, IDbContextDependencies, IDbSetCache, IDbContextPoolable, IDisposable
{
    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Unchanged"/> state.</summary>
    EntityEntry<TEntity> Attach<TEntity>(TEntity entity) where TEntity : class;

    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Unchanged"/> state.</summary>
    EntityEntry Attach(object entity);

    /// <summary>Saves all changes made in this context to the database.</summary>
    int SaveChanges();

    /// <summary>Saves all changes made in this context to the database.</summary>
    int SaveChanges(bool acceptAllChangesOnSuccess);

    /// <summary>Asynchronously saves all changes made in this context to the database.</summary>
    Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default);

    /// <summary>Asynchronously saves all changes made in this context to the database.</summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns a <see cref="DbSet{TEntity}"/> for querying and saving instances of <typeparamref name="T"/>.</summary>
    DbSet<T> Set<T>() where T : class;

    /// <summary>Returns a shared-type <see cref="DbSet{TEntity}"/> for the specified entity type name.</summary>
    DbSet<T> Set<T>(string name) where T : class;

    /// <summary>Gets access to database-related information and operations for this context.</summary>
    DatabaseFacade Database { get; }

    /// <summary>Gets access to change tracking information and operations for this context.</summary>
    ChangeTracker ChangeTracker { get; }

    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Added"/> state.</summary>
    EntityEntry Add(object entity);

    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Added"/> state.</summary>
    EntityEntry<TEntity> Add<TEntity>(TEntity entity) where TEntity : class;

    /// <summary>Asynchronously begins tracking the given entity in the <see cref="EntityState.Added"/> state.</summary>
    ValueTask<EntityEntry> AddAsync(object entity, CancellationToken cancellationToken = default);

    /// <summary>Asynchronously begins tracking the given entity in the <see cref="EntityState.Added"/> state.</summary>
    ValueTask<EntityEntry<TEntity>> AddAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default) where TEntity : class;

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Added"/> state.</summary>
    void AddRange(IEnumerable<object> entities);

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Added"/> state.</summary>
    void AddRange(params object[] entities);

    /// <summary>Asynchronously begins tracking the given entities in the <see cref="EntityState.Added"/> state.</summary>
    Task AddRangeAsync(params object[] entities);

    /// <summary>Asynchronously begins tracking the given entities in the <see cref="EntityState.Added"/> state.</summary>
    Task AddRangeAsync(IEnumerable<object> entities, CancellationToken cancellationToken = default);

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Unchanged"/> state.</summary>
    void AttachRange(IEnumerable<object> entities);

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Unchanged"/> state.</summary>
    void AttachRange(params object[] entities);

    /// <summary>Gets an <see cref="EntityEntry{TEntity}"/> providing access to change tracking for the entity.</summary>
    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    /// <summary>Gets an <see cref="EntityEntry"/> providing access to change tracking for the entity.</summary>
    EntityEntry Entry(object entity);

    /// <summary>Finds an entity with the given primary key values.</summary>
    object? Find(Type entityType, params object[] keyValues);

    /// <summary>Finds an entity of type <typeparamref name="TEntity"/> with the given primary key values.</summary>
    TEntity? Find<TEntity>(params object[] keyValues) where TEntity : class;

    /// <summary>Asynchronously finds an entity with the given primary key values.</summary>
    ValueTask<object?> FindAsync(Type entityType, object[] keyValues, CancellationToken cancellationToken);

    /// <summary>Asynchronously finds an entity of type <typeparamref name="TEntity"/> with the given primary key values.</summary>
    ValueTask<TEntity?> FindAsync<TEntity>(object[] keyValues, CancellationToken cancellationToken) where TEntity : class;

    /// <summary>Asynchronously finds an entity of type <typeparamref name="TEntity"/> with the given primary key values.</summary>
    ValueTask<TEntity?> FindAsync<TEntity>(params object[] keyValues) where TEntity : class;

    /// <summary>Asynchronously finds an entity with the given primary key values.</summary>
    ValueTask<object?> FindAsync(Type entityType, params object[] keyValues);

    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Deleted"/> state.</summary>
    EntityEntry<TEntity> Remove<TEntity>(TEntity entity) where TEntity : class;

    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Deleted"/> state.</summary>
    EntityEntry Remove(object entity);

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Deleted"/> state.</summary>
    void RemoveRange(IEnumerable<object> entities);

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Deleted"/> state.</summary>
    void RemoveRange(params object[] entities);

    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Modified"/> state.</summary>
    EntityEntry<TEntity> Update<TEntity>(TEntity entity) where TEntity : class;

    /// <summary>Begins tracking the given entity in the <see cref="EntityState.Modified"/> state.</summary>
    EntityEntry Update(object entity);

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Modified"/> state.</summary>
    void UpdateRange(params object[] entities);

    /// <summary>Begins tracking the given entities in the <see cref="EntityState.Modified"/> state.</summary>
    void UpdateRange(IEnumerable<object> entities);
}
