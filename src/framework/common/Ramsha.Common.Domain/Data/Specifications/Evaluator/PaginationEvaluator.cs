namespace Ramsha.Common.Domain;

/// <summary>
/// Applies specification <c>Skip</c> and <c>Take</c> pagination clauses.
/// </summary>
public class PaginationEvaluator : IEvaluator, IInMemoryEvaluator
{
    /// <summary>Gets the singleton evaluator instance.</summary>
    public static PaginationEvaluator Instance { get; } = new PaginationEvaluator();

    private PaginationEvaluator()
    {
    }

    /// <inheritdoc />
    public bool IsCriteriaEvaluator { get; } = false;

    /// <inheritdoc />
    public IQueryable<T> GetQuery<T>(IQueryable<T> query, ISpecification<T> specification) where T : class
    {
        if (specification.Skip > 0)
        {
            query = query.Skip(specification.Skip);
        }

        if (specification.Take >= 0)
        {
            query = query.Take(specification.Take);
        }

        return query;
    }

    /// <inheritdoc />
    public IEnumerable<T> Evaluate<T>(IEnumerable<T> query, ISpecification<T> specification)
    {
        if (specification.Skip > 0)
        {
            query = query.Skip(specification.Skip);
        }

        if (specification.Take >= 0)
        {
            query = query.Take(specification.Take);
        }

        return query;
    }
}
