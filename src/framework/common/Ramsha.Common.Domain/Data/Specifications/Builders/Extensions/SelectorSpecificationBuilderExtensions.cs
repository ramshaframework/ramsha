using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

public static partial class SpecificationBuilderExtensions
{
    /// <summary>Sets the projection selector transforming each <typeparamref name="T"/> into <typeparamref name="TResult"/>.</summary>
    public static void Select<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, TResult>> selector)
    {
        builder.Specification.Selector = selector;
    }

    /// <summary>Sets the flattening projection selector transforming each <typeparamref name="T"/> into multiple <typeparamref name="TResult"/> items.</summary>
    public static void SelectMany<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, IEnumerable<TResult>>> selector)
    {
        builder.Specification.SelectorMany = selector;
    }
}
