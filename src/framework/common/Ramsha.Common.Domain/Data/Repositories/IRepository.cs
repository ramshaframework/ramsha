using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

/// <summary>
/// Marker interface for all Ramsha repositories.
/// </summary>
public interface IRepository
{
}

/// <summary>
/// Generic repository abstraction supporting CRUD, specifications, paging, read-only queries, and aggregates.
/// </summary>
/// <typeparam name="TEntity">The entity type managed by the repository.</typeparam>
public interface IRepository<TEntity> : IRepository
    where TEntity : IEntity
{
    /// <summary>Returns the total count of entities.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns the count of entities matching <paramref name="criteria"/>.</summary>
    Task<int> CountAsync(Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Returns the count of entities matching the built specification.</summary>
    Task<int> CountAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default);

    /// <summary>Returns the count of entities matching <paramref name="specification"/>.</summary>
    Task<int> CountAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default);

    /// <summary>Deletes an entity, optionally persisting immediately.</summary>
    Task DeleteAsync(TEntity entity, bool autoSave = false, CancellationToken cancellationToken = default);

    /// <summary>Deletes a batch of entities, optionally persisting immediately.</summary>
    Task DeleteRangeAsync(IEnumerable<TEntity> entities, bool autoSave = false, CancellationToken cancellationToken = default);

    /// <summary>Adds an entity, optionally persisting immediately.</summary>
    Task<TEntity?> AddAsync(TEntity entity, bool autoSave = false, CancellationToken cancellationToken = default);

    /// <summary>Adds a batch of entities, optionally persisting immediately.</summary>
    Task AddRangeAsync(IEnumerable<TEntity> entities, bool autoSave = false, CancellationToken cancellationToken = default);

    /// <summary>Returns all tracked entities.</summary>
    Task<List<TEntity>> GetListAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns tracked entities matching <paramref name="criteria"/> with optional includes.</summary>
    Task<List<TEntity>> GetListAsync(Expression<Func<TEntity, bool>> criteria, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Returns all tracked entities with the specified navigation includes.</summary>
    Task<List<TEntity>> GetListAsync(IEnumerable<Expression<Func<TEntity, object>>> includes, CancellationToken cancellationToken = default);

    /// <summary>Returns entities matching <paramref name="specification"/>.</summary>
    Task<List<TEntity>> GetListAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default);

    /// <summary>Returns entities matching the built specification.</summary>
    Task<List<TEntity>> GetListAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default);

    /// <summary>Returns projected results matching <paramref name="specification"/>.</summary>
    Task<List<T>> GetListAsync<T>(ISpecification<TEntity, T> specification, CancellationToken cancellationToken = default);

    /// <summary>Returns projected results matching the built specification.</summary>
    Task<List<T>> GetListAsync<T>(Action<ISpecificationBuilder<TEntity, T>> specBuilder, CancellationToken cancellationToken = default);

    /// <summary>Finds the first tracked entity matching <paramref name="criteria"/>.</summary>
    Task<TEntity?> FindAsync(Expression<Func<TEntity, bool>> criteria, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Finds the first tracked entity matching the built specification.</summary>
    Task<TEntity?> FindAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default);

    /// <summary>Finds the first tracked entity matching <paramref name="specification"/>.</summary>
    Task<TEntity?> FindAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default);

    /// <summary>Returns all entities without change tracking.</summary>
    Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns untracked entities matching <paramref name="criteria"/>.</summary>
    Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(Expression<Func<TEntity, bool>> criteria, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Returns all untracked entities with the specified includes.</summary>
    Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(IEnumerable<Expression<Func<TEntity, object>>> includes, CancellationToken cancellationToken = default);

    /// <summary>Returns untracked entities matching <paramref name="specification"/>.</summary>
    Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default);

    /// <summary>Returns untracked entities matching the built specification.</summary>
    Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default);

    /// <summary>Returns untracked projected results matching <paramref name="specification"/>.</summary>
    Task<IReadOnlyList<T>> ReadOnlyListAsync<T>(ISpecification<TEntity, T> specification, CancellationToken cancellationToken = default) where T : class;

    /// <summary>Returns untracked projected results matching the built specification.</summary>
    Task<IReadOnlyList<T>> ReadOnlyListAsync<T>(Action<ISpecificationBuilder<TEntity, T>> specBuilder, CancellationToken cancellationToken = default) where T : class;

    /// <summary>Finds the first untracked entity matching <paramref name="criteria"/>.</summary>
    Task<TEntity?> ReadOnlyAsync(Expression<Func<TEntity, bool>> criteria, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Finds the first untracked entity matching <paramref name="specification"/>.</summary>
    Task<TEntity?> ReadOnlyAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default);

    /// <summary>Finds the first untracked entity matching the built specification.</summary>
    Task<TEntity?> ReadOnlyAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default);

    /// <summary>Returns an <see cref="IQueryable{TEntity}"/> rooted at the entity set.</summary>
    Task<IQueryable<TEntity>> GetQueryAsync();

    /// <summary>Returns a page of untracked entities.</summary>
    Task<PagedResult<TEntity>> GetPagedAsync(PaginationParams paginationParams, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Returns a page of projected results.</summary>
    Task<PagedResult<T>> GetPagedAsync<T>(PaginationParams paginationParams, Expression<Func<TEntity, T>> mapping, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Returns a page of projected results using a <see cref="IPageSpecification{TEntity, T}"/>.</summary>
    Task<PagedResult<T>> GetPagedAsync<T>(IPageSpecification<TEntity, T> pageSpecification, CancellationToken cancellationToken = default);

    /// <summary>Returns a page of untracked entities matching <paramref name="criteria"/>.</summary>
    Task<PagedResult<TEntity>> GetPagedAsync(PaginationParams paginationParams, Expression<Func<TEntity, bool>> criteria, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Returns a page of projected results matching <paramref name="criteria"/>.</summary>
    Task<PagedResult<T>> GetPagedAsync<T>(PaginationParams paginationParams, Expression<Func<TEntity, T>> mapping, Expression<Func<TEntity, bool>> criteria, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    // Any
    /// <summary>Returns <see langword="true"/> if any entity exists.</summary>
    Task<bool> AnyAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> if any entity matches <paramref name="criteria"/>.</summary>
    Task<bool> AnyAsync(Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    // All
    /// <summary>Returns <see langword="true"/> if all entities match <paramref name="criteria"/>.</summary>
    Task<bool> AllAsync(Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    // Max
    /// <summary>Returns the maximum projected value across all entities.</summary>
    Task<TResult?> MaxAsync<TResult>(Expression<Func<TEntity, TResult>> selector, CancellationToken cancellationToken = default);

    /// <summary>Returns the maximum projected value matching <paramref name="criteria"/>.</summary>
    Task<TResult?> MaxAsync<TResult>(Expression<Func<TEntity, TResult>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    // MaxBy
    /// <summary>Returns the entity with the maximum key value.</summary>
    Task<TEntity?> MaxByAsync<TKey>(Expression<Func<TEntity, TKey>> keySelector, CancellationToken cancellationToken = default);

    /// <summary>Returns the entity with the maximum key value matching optional <paramref name="criteria"/>.</summary>
    Task<TEntity?> MaxByAsync<TKey>(Expression<Func<TEntity, TKey>> keySelector, Expression<Func<TEntity, bool>>? criteria = null, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    // Min
    /// <summary>Returns the minimum projected value across all entities.</summary>
    Task<TResult?> MinAsync<TResult>(Expression<Func<TEntity, TResult>> selector, CancellationToken cancellationToken = default);

    /// <summary>Returns the minimum projected value matching <paramref name="criteria"/>.</summary>
    Task<TResult?> MinAsync<TResult>(Expression<Func<TEntity, TResult>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    // MinBy
    /// <summary>Returns the entity with the minimum key value.</summary>
    Task<TEntity?> MinByAsync<TKey>(Expression<Func<TEntity, TKey>> keySelector, CancellationToken cancellationToken = default);

    /// <summary>Returns the entity with the minimum key value matching optional <paramref name="criteria"/>.</summary>
    Task<TEntity?> MinByAsync<TKey>(Expression<Func<TEntity, TKey>> keySelector, Expression<Func<TEntity, bool>>? criteria = null, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    // Sum
    /// <summary>Computes the sum of a <see cref="decimal"/> selector.</summary>
    Task<decimal> SumAsync(Expression<Func<TEntity, decimal>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of a <see cref="decimal"/> selector matching <paramref name="criteria"/>.</summary>
    Task<decimal> SumAsync(Expression<Func<TEntity, decimal>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of a <see cref="double"/> selector.</summary>
    Task<double> SumAsync(Expression<Func<TEntity, double>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of a <see cref="double"/> selector matching <paramref name="criteria"/>.</summary>
    Task<double> SumAsync(Expression<Func<TEntity, double>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of a <see cref="float"/> selector.</summary>
    Task<float> SumAsync(Expression<Func<TEntity, float>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of a <see cref="float"/> selector matching <paramref name="criteria"/>.</summary>
    Task<float> SumAsync(Expression<Func<TEntity, float>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of a <see cref="long"/> selector.</summary>
    Task<long> SumAsync(Expression<Func<TEntity, long>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of a <see cref="long"/> selector matching <paramref name="criteria"/>.</summary>
    Task<long> SumAsync(Expression<Func<TEntity, long>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of an <see cref="int"/> selector.</summary>
    Task<int> SumAsync(Expression<Func<TEntity, int>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the sum of an <see cref="int"/> selector matching <paramref name="criteria"/>.</summary>
    Task<int> SumAsync(Expression<Func<TEntity, int>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    // Average
    /// <summary>Computes the average of a <see cref="decimal"/> selector.</summary>
    Task<decimal> AverageAsync(Expression<Func<TEntity, decimal>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of a <see cref="decimal"/> selector matching <paramref name="criteria"/>.</summary>
    Task<decimal> AverageAsync(Expression<Func<TEntity, decimal>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of a <see cref="double"/> selector.</summary>
    Task<double> AverageAsync(Expression<Func<TEntity, double>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of a <see cref="double"/> selector matching <paramref name="criteria"/>.</summary>
    Task<double> AverageAsync(Expression<Func<TEntity, double>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of a <see cref="float"/> selector.</summary>
    Task<float> AverageAsync(Expression<Func<TEntity, float>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of a <see cref="float"/> selector matching <paramref name="criteria"/>.</summary>
    Task<float> AverageAsync(Expression<Func<TEntity, float>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of a <see cref="long"/> selector.</summary>
    Task<double> AverageAsync(Expression<Func<TEntity, long>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of a <see cref="long"/> selector matching <paramref name="criteria"/>.</summary>
    Task<double> AverageAsync(Expression<Func<TEntity, long>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of an <see cref="int"/> selector.</summary>
    Task<double> AverageAsync(Expression<Func<TEntity, int>> selector, CancellationToken cancellationToken = default);

    /// <summary>Computes the average of an <see cref="int"/> selector matching <paramref name="criteria"/>.</summary>
    Task<double> AverageAsync(Expression<Func<TEntity, int>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default);
}

/// <summary>
/// Generic repository abstraction for entities with a strongly typed single primary key.
/// </summary>
/// <typeparam name="TEntity">The entity type.</typeparam>
/// <typeparam name="TId">The primary key type.</typeparam>
public interface IRepository<TEntity, TId> : IRepository<TEntity>
    where TId : IEquatable<TId>
    where TEntity : IEntity<TId>
{
    /// <summary>Deletes the entity with identifier <paramref name="id"/>, returning <see langword="true"/> if found.</summary>
    Task<bool> DeleteAsync(TId id, bool autoSave = false, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="true"/> if an entity with identifier <paramref name="id"/> exists.</summary>
    Task<bool> AnyAsync(TId id, CancellationToken cancellationToken = default);

    /// <summary>Finds a tracked entity by primary key.</summary>
    Task<TEntity?> FindAsync(TId id, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);

    /// <summary>Finds an untracked entity by primary key.</summary>
    Task<TEntity?> ReadOnlyAsync(TId id, IEnumerable<Expression<Func<TEntity, object>>>? includes = null, CancellationToken cancellationToken = default);
}
