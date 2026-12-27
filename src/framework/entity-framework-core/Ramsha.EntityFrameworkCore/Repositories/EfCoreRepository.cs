using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Default Entity Framework Core implementation of <see cref="IRepository{TEntity}"/>,
/// executing operations inside the active unit of work and applying specifications via <see cref="SpecificationEvaluator"/>.
/// </summary>
/// <typeparam name="TDbContext">The EF Core DbContext type hosting <typeparamref name="TEntity"/>.</typeparam>
/// <typeparam name="TEntity">The entity type.</typeparam>
public class EFCoreRepository<TDbContext, TEntity> : IRepository<TEntity>
    where TDbContext : IEFDbContext
    where TEntity : class, IEntity
{
    /// <summary>Gets or sets the property-injected service provider.</summary>
    [Injectable]
    public IServiceProvider ServiceProvider { get; set; } = default!;

    /// <summary>Gets or sets the evaluator used to apply specifications to <see cref="IQueryable{T}"/>.</summary>
    protected ISpecificationEvaluator SpecificationEvaluator { get; set; } = EfCoreSpecificationEvaluator.Default;

    /// <summary>Gets the provider for resolving the current unit-of-work <typeparamref name="TDbContext"/>.</summary>
    protected IDbContextProvider<TDbContext> DbContextProvider => ServiceProvider.GetLazyRequiredService<IDbContextProvider<TDbContext>>().Value;

    /// <summary>Gets the <see cref="IUnitOfWorkManager"/> managing active units of work.</summary>
    protected IUnitOfWorkManager UnitOfWorkManager => ServiceProvider.GetLazyRequiredService<IUnitOfWorkManager>().Value;

    /// <summary>
    /// Initializes a new instance of <see cref="EFCoreRepository{TDbContext, TEntity}"/> with a custom specification evaluator.
    /// </summary>
    public EFCoreRepository(ISpecificationEvaluator specificationEvaluator)
    {
        SpecificationEvaluator = specificationEvaluator;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="EFCoreRepository{TDbContext, TEntity}"/> using <see cref="EfCoreSpecificationEvaluator.Default"/>.
    /// </summary>
    public EFCoreRepository()
    {
    }

    /// <summary>Executes <paramref name="action"/> inside a transactional unit of work.</summary>
    protected Task<T> TransactionalUnitOfWork<T>(Func<Task<T>> action)
    {
        return UnitOfWork(action, true);
    }

    /// <summary>Executes <paramref name="action"/> inside a transactional unit of work.</summary>
    protected Task TransactionalUnitOfWork(Func<Task> action)
    {
        return UnitOfWork(action, true);
    }

    /// <summary>
    /// Executes <paramref name="action"/> within the active unit of work, beginning a reserved or new one when needed.
    /// </summary>
    protected async Task<T> UnitOfWork<T>(Func<Task<T>> action, bool isTransactional = false)
    {
        if (UnitOfWorkManager.Current is not null)
        {
            return await action();
        }

        var options = new UnitOfWorkOptions
        {
            IsTransactional = isTransactional
        };

        if (UnitOfWorkManager.TryBeginReserved(
                RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName,
                options))
        {
            var result = await action();
            if (UnitOfWorkManager.Current is not null)
            {
                await UnitOfWorkManager.Current.SaveChangesAsync();
            }

            return result;
        }

        using var uow = UnitOfWorkManager.Begin(options);
        var value = await action();
        await uow.CompleteAsync();
        return value;
    }

    /// <summary>
    /// Executes <paramref name="action"/> within the active unit of work, beginning a reserved or new one when needed.
    /// </summary>
    protected async Task UnitOfWork(Func<Task> action, bool isTransactional = false)
    {
        if (UnitOfWorkManager.Current is not null)
        {
            await action();
            return;
        }

        var options = new UnitOfWorkOptions
        {
            IsTransactional = isTransactional
        };

        if (UnitOfWorkManager.TryBeginReserved(
                RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName,
                options))
        {
            await action();
            if (UnitOfWorkManager.Current is not null)
            {
                await UnitOfWorkManager.Current.SaveChangesAsync();
            }

            return;
        }

        using var uow = UnitOfWorkManager.Begin(options);
        await action();
        await uow.CompleteAsync();
    }

    /// <summary>Resolves the active unit-of-work <typeparamref name="TDbContext"/>.</summary>
    protected virtual async Task<TDbContext> GetDbContextAsync()
        => await DbContextProvider.GetDbContextAsync();

    /// <summary>Resolves the <see cref="DbSet{TEntity}"/> from the active unit-of-work DbContext.</summary>
    protected virtual async Task<DbSet<TEntity>> GetDbSetAsync()
        => (await DbContextProvider.GetDbContextAsync()).Set<TEntity>();

    /// <inheritdoc />
    public virtual async Task<TEntity?> FindAsync(
        Expression<Func<TEntity, bool>> expression,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>().AsQueryable();
            if (includes is not null)
            {
                query = query.Include(includes);
            }

            return await query.FirstOrDefaultAsync(expression, cancellationToken);
        });
    }

    /// <inheritdoc />
    public virtual async Task<List<TEntity>> GetListAsync(CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().ToListAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public virtual async Task<TEntity?> AddAsync(TEntity entity, bool autoSave = false, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var entry = await context.Set<TEntity>().AddAsync(entity, cancellationToken);

            if (autoSave)
            {
                await context.SaveChangesAsync(cancellationToken);
            }

            return entry.Entity;
        });
    }

    /// <inheritdoc />
    public async Task<List<TEntity>> GetListAsync(
        IEnumerable<Expression<Func<TEntity, object>>> includes,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>()
                .AsQueryable()
                .Include(includes);

            return await query.ToListAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task DeleteAsync(TEntity entity, bool autoSave = false, CancellationToken cancellationToken = default)
    {
        await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            context.Remove(entity);

            if (autoSave)
            {
                await context.SaveChangesAsync(cancellationToken);
            }
        });
    }

    /// <inheritdoc />
    public async Task<List<TEntity>> GetListAsync(
        Expression<Func<TEntity, bool>> criteria,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>().AsQueryable();

            if (includes is not null)
            {
                query = query.Include(includes);
            }

            return await query.Where(criteria).ToListAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().CountAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).CountAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task DeleteRangeAsync(IEnumerable<TEntity> entities, bool autoSave = false, CancellationToken cancellationToken = default)
    {
        await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            context.RemoveRange(entities);
            if (autoSave)
            {
                await context.SaveChangesAsync(cancellationToken);
            }
        });
    }

    /// <inheritdoc />
    public async Task<IQueryable<TEntity>> GetQueryAsync()
    {
        // Resolve the set from the active DbContext; calling GetQueryAsync here
        // recurses indefinitely for paging, specification and read-only queries.
        var dbSet = await GetDbSetAsync();
        return dbSet.AsQueryable();
    }

    /// <inheritdoc />
    public async Task<PagedResult<TEntity>> GetPagedAsync(
        PaginationParams paginationParams,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        var skip = SpecificationPaging.CalculateSkip(paginationParams);
        return await UnitOfWork(async () =>
        {
            var dbContext = await GetDbContextAsync();
            var query = dbContext.Set<TEntity>();

            var total = await query.CountAsync(cancellationToken);
            var pagedResult = await query
                .Skip(skip)
                .Take(paginationParams.PageSize)
                .Include(includes)
                .AsNoTrackingWithIdentityResolution()
                .ToListAsync(cancellationToken);

            return RamshaResults.Paged(pagedResult, new RamshaPagedInfo(total, paginationParams.PageSize, paginationParams.PageNumber));
        });
    }

    /// <inheritdoc />
    public async Task<PagedResult<T>> GetPagedAsync<T>(
        PaginationParams paginationParams,
        Expression<Func<TEntity, T>> mapping,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        var skip = SpecificationPaging.CalculateSkip(paginationParams);
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();

            var total = await query.CountAsync(cancellationToken);
            var pagedResult = await query
                .Skip(skip)
                .Take(paginationParams.PageSize)
                .Include(includes)
                .AsNoTrackingWithIdentityResolution()
                .Select(mapping)
                .ToListAsync(cancellationToken);

            return RamshaResults.Paged(pagedResult, new RamshaPagedInfo(total, paginationParams.PageSize, paginationParams.PageNumber));
        });
    }

    /// <inheritdoc />
    public async Task<PagedResult<TEntity>> GetPagedAsync(
        PaginationParams paginationParams,
        Expression<Func<TEntity, bool>> criteria,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        var skip = SpecificationPaging.CalculateSkip(paginationParams);
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();

            var total = await query.CountAsync(criteria, cancellationToken);
            var pagedResult = await query
                .Where(criteria)
                .Skip(skip)
                .Take(paginationParams.PageSize)
                .Include(includes)
                .AsNoTrackingWithIdentityResolution()
                .ToListAsync(cancellationToken);

            return RamshaResults.Paged(pagedResult, new RamshaPagedInfo(total, paginationParams.PageSize, paginationParams.PageNumber));
        });
    }

    /// <inheritdoc />
    public async Task<PagedResult<T>> GetPagedAsync<T>(
        PaginationParams paginationParams,
        Expression<Func<TEntity, T>> mapping,
        Expression<Func<TEntity, bool>> criteria,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        var skip = SpecificationPaging.CalculateSkip(paginationParams);
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();

            var total = await query.CountAsync(criteria, cancellationToken);
            var pagedResult = await query
                .Where(criteria)
                .Skip(skip)
                .Take(paginationParams.PageSize)
                .Include(includes)
                .AsNoTrackingWithIdentityResolution()
                .Select(mapping)
                .ToListAsync(cancellationToken);

            return RamshaResults.Paged(pagedResult, new RamshaPagedInfo(total, paginationParams.PageSize, paginationParams.PageNumber));
        });
    }

    /// <inheritdoc />
    public async Task AddRangeAsync(IEnumerable<TEntity> entities, bool autoSave = false, CancellationToken cancellationToken = default)
    {
        await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            await context.Set<TEntity>().AddRangeAsync(entities, cancellationToken);
            if (autoSave)
            {
                await context.SaveChangesAsync(cancellationToken);
            }
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>()
                .AsNoTrackingWithIdentityResolution()
                .ToListAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(
        Expression<Func<TEntity, bool>> criteria,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>()
                .AsQueryable()
                .Include(includes);

            return await query.Where(criteria)
                .AsNoTrackingWithIdentityResolution()
                .ToListAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(
        IEnumerable<Expression<Func<TEntity, object>>> includes,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>()
                .AsQueryable()
                .Include(includes)
                .AsNoTrackingWithIdentityResolution();

            return await query.ToListAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public virtual async Task<TEntity?> ReadOnlyAsync(
        Expression<Func<TEntity, bool>> criteria,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>()
                .AsQueryable()
                .Include(includes);

            return await query.AsNoTrackingWithIdentityResolution()
                .FirstOrDefaultAsync(criteria, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<List<TEntity>> GetListAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            var results = await ApplySpecification(query, specification)
                .ToListAsync(cancellationToken);
            return PostProcess(results, specification.PostProcessingAction);
        });
    }

    /// <inheritdoc />
    public Task<List<TEntity>> GetListAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity>(specBuilder);
        return GetListAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<List<T>> GetListAsync<T>(ISpecification<TEntity, T> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            var results = await ApplySpecification(query, specification)
                .ToListAsync(cancellationToken);
            return PostProcess(results, specification.PostProcessingAction);
        });
    }

    /// <inheritdoc />
    public Task<List<T>> GetListAsync<T>(Action<ISpecificationBuilder<TEntity, T>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity, T>(specBuilder);
        return GetListAsync(spec, cancellationToken);
    }

    // Post-processing is a list boundary operation, after materialization/projection.
    // Count/Any/All and single-result reads never execute list transformations.
    private static List<TResult> PostProcess<TResult>(
        List<TResult> results,
        Func<IEnumerable<TResult>, IEnumerable<TResult>>? action)
        => action is null ? results : action(results).ToList();

    /// <summary>Applies <paramref name="specification"/> to <paramref name="query"/>.</summary>
    protected virtual IQueryable<TEntity> ApplySpecification(
        IQueryable<TEntity> query,
        ISpecification<TEntity> specification,
        bool evaluateCriteriaOnly = false)
    {
        return SpecificationEvaluator.GetQuery(query, specification, evaluateCriteriaOnly);
    }

    /// <summary>Applies a projecting <paramref name="specification"/> to <paramref name="query"/>.</summary>
    protected virtual IQueryable<TResult> ApplySpecification<TResult>(
        IQueryable<TEntity> query,
        ISpecification<TEntity, TResult> specification)
    {
        return SpecificationEvaluator.GetQuery(query, specification);
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity>(specBuilder);
        return await CountAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> CountAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            return await ApplySpecification(query, specification, true)
                .CountAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<TEntity?> FindAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity>(specBuilder);
        return await FindAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<TEntity?> FindAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            return await ApplySpecification(query, specification)
                .FirstOrDefaultAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            var results = await ApplySpecification(query, specification)
                .AsNoTrackingWithIdentityResolution()
                .ToListAsync(cancellationToken);
            return PostProcess(results, specification.PostProcessingAction);
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TEntity>> ReadOnlyListAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity>(specBuilder);
        return await ReadOnlyListAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<TEntity?> ReadOnlyAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            return await ApplySpecification(query, specification)
                .AsNoTrackingWithIdentityResolution()
                .FirstOrDefaultAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<TEntity?> ReadOnlyAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity>(specBuilder);
        return await ReadOnlyAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<PagedResult<T>> GetPagedAsync<T>(IPageSpecification<TEntity, T> pageSpecification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = (await GetQueryAsync()).AsNoTrackingWithIdentityResolution();

            var total = await CountAsync(pageSpecification, cancellationToken);
            var pagedResult = await ApplySpecification(query, pageSpecification)
                .ToListAsync(cancellationToken);

            var processed = PostProcess(pagedResult, pageSpecification.PostProcessingAction);
            return RamshaResults.Paged(
                processed,
                new RamshaPagedInfo(total, pageSpecification.PaginationParams.PageSize, pageSpecification.PaginationParams.PageNumber));
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> ReadOnlyListAsync<T>(ISpecification<TEntity, T> specification, CancellationToken cancellationToken = default)
        where T : class
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            var results = await ApplySpecification(query, specification)
                .AsNoTrackingWithIdentityResolution()
                .ToListAsync(cancellationToken);
            return PostProcess(results, specification.PostProcessingAction);
        });
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> ReadOnlyListAsync<T>(Action<ISpecificationBuilder<TEntity, T>> specBuilder, CancellationToken cancellationToken = default)
        where T : class
    {
        var spec = new Specification<TEntity, T>(specBuilder);
        return await ReadOnlyListAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AnyAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AnyAsync(criteria, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            return await ApplySpecification(query, specification, true)
                .AnyAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity>(specBuilder);
        return await AnyAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> AllAsync(Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AllAsync(criteria, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<bool> AllAsync(ISpecification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            var matching = ApplySpecification(query, specification, true);
            // Compare criteria-only cardinalities in ONE SQL statement. This works for
            // composite keys too, retains global filters and avoids the race of two
            // separate Count queries. Empty source => true (universal quantification).
            return await query.Select(_ => (bool?)(query.LongCount() == matching.LongCount()))
                .FirstOrDefaultAsync(cancellationToken) ?? true;
        });
    }

    /// <inheritdoc />
    public async Task<bool> AllAsync(Action<ISpecificationBuilder<TEntity>> specBuilder, CancellationToken cancellationToken = default)
    {
        var spec = new Specification<TEntity>(specBuilder);
        return await AllAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<TResult?> MaxAsync<TResult>(Expression<Func<TEntity, TResult>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().MaxAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<TResult?> MaxAsync<TResult>(Expression<Func<TEntity, TResult>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).MaxAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<TResult?> MaxAsync<TResult>(ISpecification<TEntity, TResult> specification, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var query = await GetQueryAsync();
            var projected = ApplySpecification(query, specification);
            return await projected.MaxAsync(cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<TEntity?> MaxByAsync<TKey>(Expression<Func<TEntity, TKey>> keySelector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return context.Set<TEntity>().AsQueryable().MaxBy(keySelector);
        });
    }

    /// <inheritdoc />
    public async Task<TEntity?> MaxByAsync<TKey>(
        Expression<Func<TEntity, TKey>> keySelector,
        Expression<Func<TEntity, bool>>? criteria = null,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>()
                .AsQueryable()
                .Include(includes);

            if (criteria is not null)
            {
                query = query.Where(criteria);
            }

            return query.MaxBy(keySelector);
        });
    }

    /// <inheritdoc />
    public async Task<TResult?> MinAsync<TResult>(Expression<Func<TEntity, TResult>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().MinAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<TResult?> MinAsync<TResult>(Expression<Func<TEntity, TResult>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).MinAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<TEntity?> MinByAsync<TKey>(Expression<Func<TEntity, TKey>> keySelector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return context.Set<TEntity>().AsQueryable().MinBy(keySelector);
        });
    }

    /// <inheritdoc />
    public async Task<TEntity?> MinByAsync<TKey>(
        Expression<Func<TEntity, TKey>> keySelector,
        Expression<Func<TEntity, bool>>? criteria = null,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>().AsQueryable().Include(includes);

            if (criteria is not null)
            {
                query = query.Where(criteria);
            }

            return query.MinBy(keySelector);
        });
    }

    /// <inheritdoc />
    public async Task<decimal> SumAsync(Expression<Func<TEntity, decimal>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<decimal> SumAsync(Expression<Func<TEntity, decimal>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> SumAsync(Expression<Func<TEntity, double>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> SumAsync(Expression<Func<TEntity, double>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<float> SumAsync(Expression<Func<TEntity, float>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<float> SumAsync(Expression<Func<TEntity, float>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<long> SumAsync(Expression<Func<TEntity, long>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<long> SumAsync(Expression<Func<TEntity, long>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<int> SumAsync(Expression<Func<TEntity, int>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<int> SumAsync(Expression<Func<TEntity, int>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).SumAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<decimal> AverageAsync(Expression<Func<TEntity, decimal>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<decimal> AverageAsync(Expression<Func<TEntity, decimal>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<float> AverageAsync(Expression<Func<TEntity, float>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<float> AverageAsync(Expression<Func<TEntity, float>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> AverageAsync(Expression<Func<TEntity, double>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> AverageAsync(Expression<Func<TEntity, double>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> AverageAsync(Expression<Func<TEntity, long>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> AverageAsync(Expression<Func<TEntity, long>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> AverageAsync(Expression<Func<TEntity, int>> selector, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().AsQueryable().AverageAsync(selector, cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<double> AverageAsync(Expression<Func<TEntity, int>> selector, Expression<Func<TEntity, bool>> criteria, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            return await context.Set<TEntity>().Where(criteria).AverageAsync(selector, cancellationToken);
        });
    }
}

/// <summary>
/// Default Entity Framework Core implementation of <see cref="IRepository{TEntity, TId}"/>
/// for entities with a strongly typed single primary key.
/// </summary>
/// <typeparam name="TDbContext">The EF Core DbContext type hosting <typeparamref name="TEntity"/>.</typeparam>
/// <typeparam name="TEntity">The entity type.</typeparam>
/// <typeparam name="TId">The entity primary key type.</typeparam>
public class EFCoreRepository<TDbContext, TEntity, TId> : EFCoreRepository<TDbContext, TEntity>, IRepository<TEntity, TId>
    where TDbContext : IEFDbContext
    where TId : IEquatable<TId>
    where TEntity : class, IEntity<TId>
{
    /// <inheritdoc />
    public async Task<TEntity?> FindAsync(
        TId id,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>()
                .AsQueryable()
                .Include(includes);

            return await query.FirstOrDefaultAsync(x => x.Id.Equals(id), cancellationToken);
        });
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(TId id, bool autoSave = false, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var entity = await context.Set<TEntity>().FindAsync([id], cancellationToken);
            if (entity is null)
            {
                return false;
            }

            context.Remove(entity);

            if (autoSave)
            {
                await context.SaveChangesAsync(cancellationToken);
            }

            return true;
        });
    }

    /// <inheritdoc />
    public async Task<bool> AnyAsync(TId id, CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var existEntity = await context.Set<TEntity>().FindAsync([id], cancellationToken);
            return existEntity is not null;
        });
    }

    /// <inheritdoc />
    public async Task<TEntity?> ReadOnlyAsync(
        TId id,
        IEnumerable<Expression<Func<TEntity, object>>>? includes = null,
        CancellationToken cancellationToken = default)
    {
        return await UnitOfWork(async () =>
        {
            var context = await GetDbContextAsync();
            var query = context.Set<TEntity>()
                .AsQueryable()
                .Include(includes);

            return await query.AsNoTrackingWithIdentityResolution().FirstOrDefaultAsync(x => x.Id.Equals(id), cancellationToken);
        });
    }
}
