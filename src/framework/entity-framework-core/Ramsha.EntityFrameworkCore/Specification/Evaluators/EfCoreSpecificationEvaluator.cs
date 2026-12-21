using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Evaluates <see cref="ISpecification{T}"/> instances against Entity Framework Core <see cref="IQueryable{T}"/> sources.
/// </summary>
public class EfCoreSpecificationEvaluator : ISpecificationEvaluator
{
    /// <summary>
    /// Gets the default shared <see cref="EfCoreSpecificationEvaluator"/> configured with all standard evaluators.
    /// </summary>
    public static EfCoreSpecificationEvaluator Default { get; } = new EfCoreSpecificationEvaluator();

    /// <summary>
    /// Gets the ordered list of evaluators applied when building a query.
    /// </summary>
    protected List<IEvaluator> Evaluators { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="EfCoreSpecificationEvaluator"/> with the default evaluator pipeline.
    /// </summary>
    public EfCoreSpecificationEvaluator()
    {
        Evaluators =
        [
            WhereEvaluator.Instance,
            SearchEvaluator.Instance,
            IncludeStringEvaluator.Instance,
            IncludeEvaluator.Instance,
            OrderEvaluator.Instance,
            PaginationEvaluator.Instance,
            QueryTagEvaluator.Instance,
        ];
    }

    /// <summary>
    /// Initializes a new instance of <see cref="EfCoreSpecificationEvaluator"/> with a custom evaluator sequence.
    /// </summary>
    /// <param name="evaluators">The evaluators to execute in order.</param>
    public EfCoreSpecificationEvaluator(IEnumerable<IEvaluator> evaluators)
    {
        Evaluators = evaluators.ToList();
    }

    /// <inheritdoc />
    public virtual IQueryable<TResult> GetQuery<T, TResult>(IQueryable<T> query, ISpecification<T, TResult> specification)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(specification);
        if (specification.Selector is null && specification.SelectorMany is null)
        {
            throw new SelectorNotFoundException();
        }

        if (specification.Selector is not null && specification.SelectorMany is not null)
        {
            throw new ConcurrentSelectorsException();
        }

        query = GetQuery(query, (ISpecification<T>)specification);

        return specification.Selector is not null
            ? query.Select(specification.Selector)
            : query.SelectMany(specification.SelectorMany!);
    }

    /// <inheritdoc />
    public virtual IQueryable<T> GetQuery<T>(IQueryable<T> query, ISpecification<T> specification, bool evaluateCriteriaOnly = false)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(specification);

        var evaluators = evaluateCriteriaOnly ? Evaluators.Where(x => x.IsCriteriaEvaluator) : Evaluators;

        foreach (var evaluator in evaluators)
        {
            query = evaluator.GetQuery(query, specification);
        }

        return query;
    }
}
