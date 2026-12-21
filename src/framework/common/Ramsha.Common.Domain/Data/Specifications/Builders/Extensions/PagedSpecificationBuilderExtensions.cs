namespace Ramsha.Common.Domain;

public static partial class SpecificationBuilderExtensions
{
    /// <summary>Limits query results to at most <paramref name="take"/> items.</summary>
    public static ISpecificationBuilder<T, TResult> Take<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        int take)
    {
        Take((ISpecificationBuilder<T>)builder, take, true);
        return builder;
    }

    /// <summary>Conditionally limits query results to at most <paramref name="take"/> items.</summary>
    public static ISpecificationBuilder<T, TResult> Take<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        int take,
        bool condition)
    {
        Take((ISpecificationBuilder<T>)builder, take, condition);
        return builder;
    }

    /// <summary>Limits query results to at most <paramref name="take"/> items.</summary>
    public static ISpecificationBuilder<T> Take<T>(
        this ISpecificationBuilder<T> builder,
        int take)
        => Take(builder, take, true);

    /// <summary>Conditionally limits query results to at most <paramref name="take"/> items.</summary>
    public static ISpecificationBuilder<T> Take<T>(
        this ISpecificationBuilder<T> builder,
        int take,
        bool condition)
    {
        if (condition)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(take);
            if (builder.Specification.Take != -1)
            {
                throw new DuplicateTakeException();
            }

            builder.Specification.Take = take;
        }

        return builder;
    }

    /// <summary>Skips the first <paramref name="skip"/> items of the query results.</summary>
    public static ISpecificationBuilder<T, TResult> Skip<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        int skip)
    {
        Skip((ISpecificationBuilder<T>)builder, skip, true);
        return builder;
    }

    /// <summary>Conditionally skips the first <paramref name="skip"/> items of the query results.</summary>
    public static ISpecificationBuilder<T, TResult> Skip<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        int skip,
        bool condition)
    {
        Skip((ISpecificationBuilder<T>)builder, skip, condition);
        return builder;
    }

    /// <summary>Skips the first <paramref name="skip"/> items of the query results.</summary>
    public static ISpecificationBuilder<T> Skip<T>(
        this ISpecificationBuilder<T> builder,
        int skip)
        => Skip(builder, skip, true);

    /// <summary>Conditionally skips the first <paramref name="skip"/> items of the query results.</summary>
    public static ISpecificationBuilder<T> Skip<T>(
        this ISpecificationBuilder<T> builder,
        int skip,
        bool condition)
    {
        if (condition)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(skip);
            if (builder.Specification.Skip != -1)
            {
                throw new DuplicateSkipException();
            }

            builder.Specification.Skip = skip;
        }

        return builder;
    }
}
