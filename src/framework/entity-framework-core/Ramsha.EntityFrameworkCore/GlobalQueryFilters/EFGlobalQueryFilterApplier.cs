using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Combines and applies matching <see cref="IEFGlobalQueryFilterProvider{TDbContext}"/> expressions
/// onto EF Core entity type builders during model creation.
/// </summary>
/// <typeparam name="TDbContext">The target DbContext type.</typeparam>
public class EFGlobalQueryFilterApplier<TDbContext>
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    private bool ShouldApplyFilterForEntity(Type filterType, Type entityType)
    {
        return filterType.IsAssignableFrom(entityType) || entityType == filterType;
    }

    /// <summary>
    /// Applies all applicable query filter expressions from <paramref name="filterProviders"/>
    /// to <paramref name="entityTypeBuilder"/>, combining multiple filters with logical AND.
    /// </summary>
    public void ApplyFilters(
        IEnumerable<IEFGlobalQueryFilterProvider<TDbContext>> filterProviders,
        Type entityClrType,
        EntityTypeBuilder entityTypeBuilder,
        TDbContext dbContext)
    {
        LambdaExpression? combined = null;

        foreach (var filter in filterProviders)
        {
            if (!ShouldApplyFilterForEntity(filter.FilterType, entityClrType))
            {
                continue;
            }

            var lambda = filter.GetFilter(dbContext);
            if (lambda == null)
            {
                continue;
            }

            var finalLambda = entityClrType == filter.FilterType
                ? lambda
                : ExpressionHelpers.ConvertToEntityType(lambda, entityClrType);

            combined = combined == null
                ? finalLambda
                : ExpressionHelpers.CombineExpressions(
                    (dynamic)combined,
                    (dynamic)finalLambda,
                    ExpressionHelpers.CombineOperator.And);
        }

        if (combined != null)
        {
            entityTypeBuilder.HasQueryFilter(combined);
        }
    }

    /// <summary>
    /// Applies all applicable query filter expressions from <paramref name="filterProviders"/>
    /// to every entity type in <paramref name="modelBuilder"/>.
    /// </summary>
    public void ApplyFilters(
        IEnumerable<IEFGlobalQueryFilterProvider<TDbContext>> filterProviders,
        ModelBuilder modelBuilder,
        TDbContext dbContext)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var entityClrType = entityType.ClrType;
            var entityBuilder = modelBuilder.Entity(entityClrType);
            ApplyFilters(filterProviders, entityClrType, entityBuilder, dbContext);
        }
    }
}
