namespace Ramsha.Common.Domain;

/// <summary>
/// Extension methods for composing <see cref="Specification{T}"/> instances.
/// </summary>
public static class SpecificationExtensions
{
    /// <summary>
    /// Clones <paramref name="source"/> and applies the selector and post-processing transform from <paramref name="projectionSpec"/>.
    /// </summary>
    public static Specification<T, TResult> WithProjectionOf<T, TResult>(
        this Specification<T> source,
        Specification<T, TResult> projectionSpec) where T : IEntity
    {
        var newSpec = source.Clone<TResult>();
        newSpec.Selector = projectionSpec.Selector;
        newSpec.SelectorMany = projectionSpec.SelectorMany;
        newSpec.PostProcessingAction = projectionSpec.PostProcessingAction;
        return newSpec;
    }
}
