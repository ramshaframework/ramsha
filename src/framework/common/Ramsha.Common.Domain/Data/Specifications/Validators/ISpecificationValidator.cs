namespace Ramsha.Common.Domain;

/// <summary>
/// Validates whether a single entity instance satisfies a specification's filter criteria.
/// </summary>
public interface ISpecificationValidator
{
    /// <summary>Returns <see langword="true"/> if <paramref name="entity"/> satisfies <paramref name="specification"/>.</summary>
    bool IsValid<T>(T entity, ISpecification<T> specification);
}
