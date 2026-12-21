using System.Linq.Expressions;
using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Built-in EF Core global query filter excluding soft-deleted (<see cref="ISoftDelete"/>) entities.
/// </summary>
/// <typeparam name="TDbContext">The DbContext type.</typeparam>
public class SoftDeleteFilterProvider<TDbContext> : EFGlobalQueryFilterProvider<TDbContext, ISoftDelete>
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    /// <inheritdoc />
    protected override Expression<Func<ISoftDelete, bool>> CreateFilterExpression(TDbContext dbContext)
    {
        return softDelete => !softDelete.DeletionDate.HasValue;
    }
}
