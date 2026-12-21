using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

/// <summary>
/// Encapsulates query criteria, includes, ordering, paging, and projection into <typeparamref name="TResult"/>.
/// </summary>
public interface ISpecification<T, TResult> : ISpecification<T>
{
    /// <summary>Gets the fluent builder used to configure this projected specification.</summary>
    new ISpecificationBuilder<T, TResult> Query { get; }

    /// <summary>Gets the single-item projection expression, if configured.</summary>
    Expression<Func<T, TResult>>? Selector { get; }

    /// <summary>Gets the collection-flattening projection expression, if configured.</summary>
    Expression<Func<T, IEnumerable<TResult>>>? SelectorMany { get; }

    /// <summary>
    /// Transforms materialized projected lists once, after source paging and
    /// projection. Entity-level post-processing is not applied to projected queries.
    /// Does not affect Count/Any/All, single-result reads, or database totals.
    /// </summary>
    new Func<IEnumerable<TResult>, IEnumerable<TResult>>? PostProcessingAction { get; }

    /// <summary>Evaluates this projected specification in memory against <paramref name="entities"/>.</summary>
    new IEnumerable<TResult> Evaluate(IEnumerable<T> entities);
}

/// <summary>
/// Encapsulates reusable query logic for entity type <typeparamref name="T"/>.
/// </summary>
public interface ISpecification<T>
{
    /// <summary>Gets the fluent builder used to configure this specification.</summary>
    ISpecificationBuilder<T> Query { get; }

    /// <summary>Gets an arbitrary metadata bag associated with this specification.</summary>
    Dictionary<string, object> Items { get; }

    /// <summary>Gets the filter expressions.</summary>
    IEnumerable<WhereExpressionInfo<T>> WhereExpressions { get; }

    /// <summary>Gets the ordering expressions.</summary>
    IEnumerable<OrderExpressionInfo<T>> OrderExpressions { get; }

    /// <summary>Gets the strongly typed include expressions.</summary>
    IEnumerable<IncludeExpressionInfo> IncludeExpressions { get; }

    /// <summary>Gets the string-based include navigation paths.</summary>
    IEnumerable<string> IncludeStrings { get; }

    /// <summary>Gets the SQL LIKE search criteria.</summary>
    IEnumerable<SearchExpressionInfo<T>> SearchCriteria { get; }

    /// <summary>Gets the maximum number of items to return, or <c>-1</c> when unlimited.</summary>
    int Take { get; }

    /// <summary>Gets the number of items to skip, or <c>-1</c> when unset.</summary>
    int Skip { get; }

    /// <summary>
    /// Transforms materialized entity lists once, after paging. Does not
    /// affect Count/Any/All, single-result reads, or the database paging total.
    /// </summary>
    Func<IEnumerable<T>, IEnumerable<T>>? PostProcessingAction { get; }

    /// <summary>Gets diagnostic query tags attached to this specification.</summary>
    IEnumerable<string> QueryTags { get; }

    /// <summary>Gets a value indicating whether query caching is enabled.</summary>
    bool CacheEnabled { get; }

    /// <summary>Gets the cache key when caching is enabled.</summary>
    string? CacheKey { get; }

    /// <summary>Evaluates this specification in memory against <paramref name="entities"/>.</summary>
    IEnumerable<T> Evaluate(IEnumerable<T> entities);

    /// <summary>Returns <see langword="true"/> if <paramref name="entity"/> satisfies all criteria.</summary>
    bool IsSatisfiedBy(T entity);
}
