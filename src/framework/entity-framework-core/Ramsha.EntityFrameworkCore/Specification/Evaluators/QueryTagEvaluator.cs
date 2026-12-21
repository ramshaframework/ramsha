using Ramsha.Common.Domain;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Specification evaluator applying EF Core SQL query tags via <c>TagWith</c>.
/// </summary>
public class QueryTagEvaluator : IEvaluator
{
    private QueryTagEvaluator()
    {
    }

    /// <summary>Singleton instance of <see cref="QueryTagEvaluator"/>.</summary>
    public static QueryTagEvaluator Instance { get; } = new();

    /// <inheritdoc />
    public bool IsCriteriaEvaluator { get; } = true;

    /// <inheritdoc />
    public IQueryable<T> GetQuery<T>(IQueryable<T> query, ISpecification<T> specification) where T : class
    {
        if (specification is Specification<T> spec)
        {
            if (spec.OneOrManyQueryTags.IsEmpty)
            {
                return query;
            }

            if (spec.OneOrManyQueryTags.HasSingleItem)
            {
                return query.TagWith(spec.OneOrManyQueryTags.Single);
            }

            foreach (var tag in spec.OneOrManyQueryTags.List)
            {
                query = query.TagWith(tag);
            }

            return query;
        }

        foreach (var tag in specification.QueryTags)
        {
            query = query.TagWith(tag);
        }

        return query;
    }
}
