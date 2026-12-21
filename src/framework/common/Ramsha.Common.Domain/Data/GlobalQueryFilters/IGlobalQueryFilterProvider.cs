using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

/// <summary>
/// Marker interface for providers supplying global query filter expressions.
/// </summary>
public interface IGlobalQueryFilterProvider
{
    /// <summary>Gets the entity or interface type the filter applies to.</summary>
    Type FilterType { get; }
}

/// <summary>
/// Supplies a global query filter lambda expression bound to <typeparamref name="TDbContext"/>.
/// </summary>
/// <typeparam name="TDbContext">The DbContext type.</typeparam>
public interface IGlobalQueryFilterProvider<TDbContext> : IGlobalQueryFilterProvider
    where TDbContext : IRamshaDbContext
{
    /// <summary>Builds the predicate expression for <paramref name="dbContext"/>, or <see langword="null"/> to skip.</summary>
    LambdaExpression? GetFilter(TDbContext dbContext);
}
