using System.Collections.Concurrent;
using System.Linq.Expressions;
using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Base class for EF Core global query filter providers that automatically gate filter predicates
/// on <see cref="RamshaEFDbContext{TDbContext}.IsFilterEnabled{TFilter}"/>.
/// </summary>
/// <typeparam name="TDbContext">The target DbContext type.</typeparam>
/// <typeparam name="TFilter">The marker interface or entity base type the filter targets.</typeparam>
public abstract class EFGlobalQueryFilterProvider<TDbContext, TFilter> : IEFGlobalQueryFilterProvider<TDbContext>
    where TFilter : class
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    private static readonly ConcurrentDictionary<string, LambdaExpression> _cache = new();

    /// <inheritdoc />
    public Type FilterType => typeof(TFilter);

    /// <summary>
    /// Creates the predicate applied when <typeparamref name="TFilter"/> is enabled.
    /// </summary>
    protected abstract Expression<Func<TFilter, bool>> CreateFilterExpression(TDbContext dbContext);

    LambdaExpression? IGlobalQueryFilterProvider<TDbContext>.GetFilter(TDbContext dbContext)
    {
        return ExpressionHelpers.CombineExpressions(
            x => !dbContext.IsFilterEnabled<TFilter>(),
            CreateFilterExpression(dbContext),
            ExpressionHelpers.CombineOperator.Or);
    }
}
