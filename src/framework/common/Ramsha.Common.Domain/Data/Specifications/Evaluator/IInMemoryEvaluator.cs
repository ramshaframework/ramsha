namespace Ramsha.Common.Domain;

/// <summary>
/// Evaluates specifications against in-memory <see cref="IEnumerable{T}"/> sequences.
/// </summary>
public class InMemorySpecificationEvaluator : IInMemorySpecificationEvaluator
{
    /// <summary>Gets the default shared evaluator instance.</summary>
    public static InMemorySpecificationEvaluator Default { get; } = new InMemorySpecificationEvaluator();

    /// <summary>Gets the ordered pipeline of in-memory clause evaluators.</summary>
    protected List<IInMemoryEvaluator> Evaluators { get; }

    /// <summary>Initializes a new instance using the default evaluator pipeline.</summary>
    public InMemorySpecificationEvaluator()
    {
        Evaluators =
        [
            WhereEvaluator.Instance,
            SearchMemoryEvaluator.Instance,
            OrderEvaluator.Instance,
            PaginationEvaluator.Instance
        ];
    }

    /// <summary>Initializes a new instance using a custom sequence of evaluators.</summary>
    public InMemorySpecificationEvaluator(IEnumerable<IInMemoryEvaluator> evaluators)
    {
        Evaluators = evaluators.ToList();
    }

    /// <inheritdoc />
    public virtual IEnumerable<TResult> Evaluate<T, TResult>(IEnumerable<T> source, ISpecification<T, TResult> specification)
    {
        if (specification.Selector is null && specification.SelectorMany is null)
        {
            throw new SelectorNotFoundException();
        }

        if (specification.Selector != null && specification.SelectorMany != null)
        {
            throw new ConcurrentSelectorsException();
        }

        // Projected queries apply only TResult post-processing, just like the
        // database path. Do not execute a hidden T action before projection.
        var baseQuery = EvaluateCore(source, specification);

        var resultQuery = specification.Selector != null
            ? baseQuery.Select(specification.Selector.Compile())
            : baseQuery.SelectMany(specification.SelectorMany!.Compile());

        return specification.PostProcessingAction is null
            ? resultQuery
            : specification.PostProcessingAction(resultQuery);
    }

    /// <inheritdoc />
    public virtual IEnumerable<T> Evaluate<T>(IEnumerable<T> source, ISpecification<T> specification)
    {
        var result = EvaluateCore(source, specification);
        return specification.PostProcessingAction is null
            ? result
            : specification.PostProcessingAction(result);
    }

    private IEnumerable<T> EvaluateCore<T>(IEnumerable<T> source, ISpecification<T> specification)
    {
        foreach (var evaluator in Evaluators)
        {
            source = evaluator.Evaluate(source, specification);
        }

        return source;
    }
}

/// <summary>
/// Evaluates one clause of a specification against an in-memory sequence.
/// </summary>
public interface IInMemoryEvaluator
{
    /// <summary>Applies this evaluator's specification clause to <paramref name="query"/>.</summary>
    IEnumerable<T> Evaluate<T>(IEnumerable<T> query, ISpecification<T> specification);
}

/// <summary>
/// Orchestrates in-memory evaluation of entity and projected specifications.
/// </summary>
public interface IInMemorySpecificationEvaluator
{
    /// <summary>Evaluates a projected specification against <paramref name="source"/>.</summary>
    IEnumerable<TResult> Evaluate<T, TResult>(IEnumerable<T> source, ISpecification<T, TResult> specification);

    /// <summary>Evaluates an entity specification against <paramref name="source"/>.</summary>
    IEnumerable<T> Evaluate<T>(IEnumerable<T> source, ISpecification<T> specification);
}

/// <summary>
/// Translates specifications into provider-backed <see cref="IQueryable{T}"/> queries.
/// </summary>
public interface ISpecificationEvaluator
{
    /// <summary>Applies a projected specification to <paramref name="inputQuery"/>.</summary>
    IQueryable<TResult> GetQuery<T, TResult>(IQueryable<T> inputQuery, ISpecification<T, TResult> specification) where T : class;

    /// <summary>Applies an entity specification to <paramref name="inputQuery"/>.</summary>
    IQueryable<T> GetQuery<T>(IQueryable<T> inputQuery, ISpecification<T> specification, bool evaluateCriteriaOnly = false) where T : class;
}
