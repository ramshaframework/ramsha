using System.ComponentModel;
using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

/// <summary>
/// Base class for defining reusable query specifications against entity type <typeparamref name="T"/>.
/// </summary>
public class Specification<T> : ISpecification<T>
{
    // Retained for source compatibility only. Fluent builders no longer read/write this field.
    [Obsolete("Chain state is now private to each fluent builder; this field is no longer used.")]
    [ThreadStatic]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static bool IsChainDiscarded;

    private OneOrMany<WhereExpressionInfo<T>> _whereExpressions = new();
    private OneOrMany<SearchExpressionInfo<T>> _searchExpressions = new();
    private OneOrMany<OrderExpressionInfo<T>> _orderExpressions = new();
    private OneOrMany<IncludeExpressionInfo> _includeExpressions = new();
    private OneOrMany<string> _includeStrings = new();
    private OneOrMany<string> _queryTags = new();
    private Dictionary<string, object>? _items;

    /// <inheritdoc />
    public ISpecificationBuilder<T> Query => _builder;

    /// <summary>Underlying fluent builder instance for derived specifications.</summary>
    protected readonly ISpecificationBuilder<T> _builder;

    /// <summary>Initializes a new instance of <see cref="Specification{T}"/>.</summary>
    public Specification()
    {
        _builder = new SpecificationBuilder<T>(this);
    }

    internal Specification(Action<ISpecificationBuilder<T>> queryAction)
    {
        var builder = new SpecificationBuilder<T>(this);
        queryAction(builder);
        _builder = builder;
    }

    /// <summary>Gets the evaluator used by <see cref="Evaluate(IEnumerable{T})"/>.</summary>
    protected virtual IInMemorySpecificationEvaluator Evaluator => InMemorySpecificationEvaluator.Default;

    /// <summary>Gets the validator used by <see cref="IsSatisfiedBy(T)"/>.</summary>
    protected virtual ISpecificationValidator Validator => SpecificationValidator.Default;

    /// <inheritdoc />
    public virtual IEnumerable<T> Evaluate(IEnumerable<T> entities)
    {
        var evaluator = Evaluator;
        return evaluator.Evaluate(entities, this);
    }

    /// <inheritdoc />
    public virtual bool IsSatisfiedBy(T entity)
    {
        var validator = Validator;
        return validator.IsValid(entity, this);
    }

    /// <inheritdoc />
    public Func<IEnumerable<T>, IEnumerable<T>>? PostProcessingAction { get; internal set; }

    /// <inheritdoc />
    public string? CacheKey { get; internal set; }

    /// <inheritdoc />
    public bool CacheEnabled => CacheKey is not null;

    /// <inheritdoc />
    public int Take { get; internal set; } = -1;

    /// <inheritdoc />
    public int Skip { get; internal set; } = -1;

    /// <inheritdoc />
    public Dictionary<string, object> Items => _items ??= [];

    /// <inheritdoc />
    public IEnumerable<WhereExpressionInfo<T>> WhereExpressions => _whereExpressions.Values;

    /// <inheritdoc />
    public IEnumerable<SearchExpressionInfo<T>> SearchCriteria => _searchExpressions.Values;

    /// <inheritdoc />
    public IEnumerable<OrderExpressionInfo<T>> OrderExpressions => _orderExpressions.Values;

    /// <inheritdoc />
    public IEnumerable<IncludeExpressionInfo> IncludeExpressions => _includeExpressions.Values;

    /// <inheritdoc />
    public IEnumerable<string> IncludeStrings => _includeStrings.Values;

    /// <inheritdoc />
    public IEnumerable<string> QueryTags => _queryTags.Values;

    internal OneOrMany<WhereExpressionInfo<T>> OneOrManyWhereExpressions => _whereExpressions;
    internal OneOrMany<SearchExpressionInfo<T>> OneOrManySearchExpressions => _searchExpressions;
    internal OneOrMany<OrderExpressionInfo<T>> OneOrManyOrderExpressions => _orderExpressions;
    internal OneOrMany<IncludeExpressionInfo> OneOrManyIncludeExpressions => _includeExpressions;
    internal OneOrMany<string> OneOrManyIncludeStrings => _includeStrings;
    internal OneOrMany<string> OneOrManyQueryTags => _queryTags;

    internal void Add(WhereExpressionInfo<T> whereExpression) => _whereExpressions.Add(whereExpression);
    internal void Add(SearchExpressionInfo<T> searchExpression) => _searchExpressions.AddSorted(searchExpression, SearchExpressionComparer<T>.Default);
    internal void Add(OrderExpressionInfo<T> orderExpression) => _orderExpressions.Add(orderExpression);
    internal void Add(IncludeExpressionInfo includeExpression) => _includeExpressions.Add(includeExpression);
    internal void Add(string includeString) => _includeStrings.Add(includeString);
    internal void AddQueryTag(string queryTag) => _queryTags.Add(queryTag);

    internal Specification<T> Clone()
    {
        var newSpec = new Specification<T>();
        CopyState(this, newSpec);
        return newSpec;
    }

    internal Specification<T, TResult> Clone<TResult>()
    {
        var newSpec = new Specification<T, TResult>();
        CopyState(this, newSpec);
        return newSpec;
    }

    private static void CopyState(Specification<T> source, Specification<T> target)
    {
        target.PostProcessingAction = source.PostProcessingAction;
        target.CacheKey = source.CacheKey;
        target.Take = source.Take;
        target.Skip = source.Skip;
        target._whereExpressions = source._whereExpressions.Clone();
        target._searchExpressions = source._searchExpressions.Clone();
        target._orderExpressions = source._orderExpressions.Clone();
        target._includeExpressions = source._includeExpressions.Clone();
        target._includeStrings = source._includeStrings.Clone();
        target._queryTags = source._queryTags.Clone();
        if (source._items is not null)
        {
            target._items = new Dictionary<string, object>(source._items);
        }
    }
}

/// <summary>
/// Base class for defining reusable query specifications that project <typeparamref name="T"/> into <typeparamref name="TResult"/>.
/// </summary>
public class Specification<T, TResult> : Specification<T>, ISpecification<T, TResult>
{
    /// <inheritdoc />
    public new ISpecificationBuilder<T, TResult> Query => new SpecificationBuilder<T, TResult>(this);

    /// <inheritdoc />
    public Expression<Func<T, TResult>>? Selector { get; internal set; }

    /// <inheritdoc />
    public Expression<Func<T, IEnumerable<TResult>>>? SelectorMany { get; internal set; }

    /// <inheritdoc />
    public new Func<IEnumerable<TResult>, IEnumerable<TResult>>? PostProcessingAction { get; internal set; }

    /// <summary>Underlying fluent builder instance for derived projected specifications.</summary>
    protected new readonly ISpecificationBuilder<T, TResult> _builder;

    /// <summary>Initializes a new instance of <see cref="Specification{T, TResult}"/>.</summary>
    public Specification()
    {
        _builder = new SpecificationBuilder<T, TResult>(this);
    }

    internal Specification(Action<ISpecificationBuilder<T, TResult>> queryAction)
    {
        var builder = new SpecificationBuilder<T, TResult>(this);
        queryAction(builder);
        _builder = builder;
    }

    /// <inheritdoc />
    public new virtual IEnumerable<TResult> Evaluate(IEnumerable<T> entities)
    {
        var evaluator = Evaluator;
        return evaluator.Evaluate(entities, this);
    }
}
