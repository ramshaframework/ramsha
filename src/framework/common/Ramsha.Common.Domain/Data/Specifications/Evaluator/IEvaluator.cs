namespace Ramsha.Common.Domain;

/// <summary>
/// Evaluates one clause of a specification against an <see cref="IQueryable{T}"/>.
/// </summary>
public interface IEvaluator
{
    /// <summary>Gets a value indicating whether this evaluator filters matching rows (criteria-only evaluation).</summary>
    bool IsCriteriaEvaluator { get; }

    /// <summary>Applies this evaluator's specification clause to <paramref name="query"/>.</summary>
    IQueryable<T> GetQuery<T>(IQueryable<T> query, ISpecification<T> specification) where T : class;
}
