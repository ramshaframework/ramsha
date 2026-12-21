namespace Ramsha.Common.Domain;

/// <summary>
/// Evaluates a single specification criterion against an entity instance.
/// </summary>
public interface IValidator
{
    /// <summary>Returns <see langword="true"/> if <paramref name="entity"/> satisfies this validator's criterion.</summary>
    bool IsValid<T>(T entity, ISpecification<T> specification);
}
