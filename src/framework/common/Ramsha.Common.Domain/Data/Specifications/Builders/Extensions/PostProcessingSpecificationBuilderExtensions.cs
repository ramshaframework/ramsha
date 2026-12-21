namespace Ramsha.Common.Domain;

public static partial class SpecificationBuilderExtensions
{
    /// <summary>Registers a post-processing transform applied to materialized projected results.</summary>
    public static ISpecificationBuilder<T, TResult> PostProcessingAction<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        Func<IEnumerable<TResult>, IEnumerable<TResult>> filter)
    {
        builder.Specification.PostProcessingAction = filter;
        return builder;
    }

    /// <summary>Registers a post-processing transform applied to materialized entity results.</summary>
    public static ISpecificationBuilder<T> PostProcessingAction<T>(
        this ISpecificationBuilder<T> builder,
        Func<IEnumerable<T>, IEnumerable<T>> filter)
    {
        builder.Specification.PostProcessingAction = filter;
        return builder;
    }
}
