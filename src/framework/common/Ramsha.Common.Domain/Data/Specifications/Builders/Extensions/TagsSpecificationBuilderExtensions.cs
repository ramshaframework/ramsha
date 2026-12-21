namespace Ramsha.Common.Domain;

public static partial class SpecificationBuilderExtensions
{
    /// <summary>Adds a diagnostic query tag to the specification.</summary>
    public static ISpecificationBuilder<T, TResult> TagWith<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        string tag)
    {
        TagWith((ISpecificationBuilder<T>)builder, tag, true);
        return builder;
    }

    /// <summary>Conditionally adds a diagnostic query tag to the specification.</summary>
    public static ISpecificationBuilder<T, TResult> TagWith<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        string tag,
        bool condition)
    {
        TagWith((ISpecificationBuilder<T>)builder, tag, condition);
        return builder;
    }

    /// <summary>Adds a diagnostic query tag to the specification.</summary>
    public static ISpecificationBuilder<T> TagWith<T>(
        this ISpecificationBuilder<T> builder,
        string tag)
        => TagWith(builder, tag, true);

    /// <summary>Conditionally adds a diagnostic query tag to the specification.</summary>
    public static ISpecificationBuilder<T> TagWith<T>(
        this ISpecificationBuilder<T> builder,
        string tag,
        bool condition)
    {
        if (condition)
        {
            builder.Specification.AddQueryTag(tag);
        }

        return builder;
    }
}
