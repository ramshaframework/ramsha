using System.Linq.Expressions;

namespace Ramsha.Common.Domain;

public static partial class SpecificationBuilderExtensions
{
    public static IOrderedSpecificationBuilder<T, TResult> OrderBy<T, TResult>(this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector) => OrderBy(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T, TResult> OrderBy<T, TResult>(this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition;
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.OrderBy));
        return new SpecificationBuilder<T, TResult>(builder.Specification, discarded);
    }

    public static IOrderedSpecificationBuilder<T> OrderBy<T>(this ISpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector) => OrderBy(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T> OrderBy<T>(this ISpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition;
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.OrderBy));
        return new SpecificationBuilder<T>(builder.Specification, discarded);
    }

    public static IOrderedSpecificationBuilder<T, TResult> OrderByDescending<T, TResult>(this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector) => OrderByDescending(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T, TResult> OrderByDescending<T, TResult>(this ISpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition;
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.OrderByDescending));
        return new SpecificationBuilder<T, TResult>(builder.Specification, discarded);
    }

    public static IOrderedSpecificationBuilder<T> OrderByDescending<T>(this ISpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector) => OrderByDescending(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T> OrderByDescending<T>(this ISpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition;
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.OrderByDescending));
        return new SpecificationBuilder<T>(builder.Specification, discarded);
    }

    public static IOrderedSpecificationBuilder<T, TResult> ThenBy<T, TResult>(this IOrderedSpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector) => ThenBy(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T, TResult> ThenBy<T, TResult>(this IOrderedSpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition || SpecificationBuilder<T>.IsDiscarded(builder);
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.ThenBy));
        return new SpecificationBuilder<T, TResult>(builder.Specification, discarded);
    }

    public static IOrderedSpecificationBuilder<T> ThenBy<T>(this IOrderedSpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector) => ThenBy(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T> ThenBy<T>(this IOrderedSpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition || SpecificationBuilder<T>.IsDiscarded(builder);
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.ThenBy));
        return new SpecificationBuilder<T>(builder.Specification, discarded);
    }

    public static IOrderedSpecificationBuilder<T, TResult> ThenByDescending<T, TResult>(this IOrderedSpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector) => ThenByDescending(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T, TResult> ThenByDescending<T, TResult>(this IOrderedSpecificationBuilder<T, TResult> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition || SpecificationBuilder<T>.IsDiscarded(builder);
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.ThenByDescending));
        return new SpecificationBuilder<T, TResult>(builder.Specification, discarded);
    }

    public static IOrderedSpecificationBuilder<T> ThenByDescending<T>(this IOrderedSpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector) => ThenByDescending(builder, keySelector, true);

    public static IOrderedSpecificationBuilder<T> ThenByDescending<T>(this IOrderedSpecificationBuilder<T> builder,
        Expression<Func<T, object?>> keySelector, bool condition)
    {
        var discarded = !condition || SpecificationBuilder<T>.IsDiscarded(builder);
        if (!discarded) builder.Specification.Add(new OrderExpressionInfo<T>(keySelector, OrderTypeEnum.ThenByDescending));
        return new SpecificationBuilder<T>(builder.Specification, discarded);
    }

}
