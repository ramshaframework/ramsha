using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

/// <summary>
/// Encapsulates a filter predicate expression and its lazily compiled delegate.
/// </summary>
public class WhereExpressionInfo<T>
{
    private Func<T, bool>? _filterFunc;

    /// <summary>
    /// Creates an instance of <see cref="WhereExpressionInfo{T}"/>.
    /// </summary>
    /// <param name="filter">Condition which should be satisfied by instances of <typeparamref name="T"/>.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="filter"/> is null.</exception>
    public WhereExpressionInfo(Expression<Func<T, bool>> filter)
    {
        _ = filter ?? throw new ArgumentNullException(nameof(filter));
        Filter = filter;
    }

    /// <summary>
    /// Condition which should be satisfied by instances of <typeparamref name="T"/>.
    /// </summary>
    public Expression<Func<T, bool>> Filter { get; }

    /// <summary>
    /// Compiled <see cref="Filter"/>.
    /// </summary>
    public Func<T, bool> FilterFunc => _filterFunc ??= Filter.Compile();
}
