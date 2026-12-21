using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

/// <summary>
/// Fluent extension methods for configuring <see cref="ISpecificationBuilder{T}"/> instances.
/// </summary>
public static partial class SpecificationBuilderExtensions
{
    /// <summary>Adds a filter predicate to the specification.</summary>
    public static ISpecificationBuilder<T, TResult> Where<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, bool>> predicate)
    {
        Where((ISpecificationBuilder<T>)builder, predicate, true);
        return builder;
    }

    /// <summary>Conditionally adds a filter predicate to the specification.</summary>
    public static ISpecificationBuilder<T, TResult> Where<T, TResult>(
        this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, bool>> predicate,
        bool condition)
    {
        Where((ISpecificationBuilder<T>)builder, predicate, condition);
        return builder;
    }

    /// <summary>Adds a filter predicate to the specification.</summary>
    public static ISpecificationBuilder<T> Where<T>(
        this ISpecificationBuilder<T> builder,
        Expression<Func<T, bool>> predicate)
        => Where(builder, predicate, true);

    /// <summary>Conditionally adds a filter predicate to the specification.</summary>
    public static ISpecificationBuilder<T> Where<T>(
        this ISpecificationBuilder<T> builder,
        Expression<Func<T, bool>> predicate,
        bool condition)
    {
        if (condition)
        {
            var expr = new WhereExpressionInfo<T>(predicate);
            builder.Specification.Add(expr);
        }

        return builder;
    }
}
