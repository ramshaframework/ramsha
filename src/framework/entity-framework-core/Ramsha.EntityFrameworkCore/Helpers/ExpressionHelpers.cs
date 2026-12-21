using System.Linq.Expressions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Helpers for composing and rebinding LINQ expression trees used by global query filters.
/// </summary>
public static class ExpressionHelpers
{
    /// <summary>
    /// Logical operator used when combining two predicate expressions.
    /// </summary>
    public enum CombineOperator
    {
        /// <summary>Logical short-circuit AND (<c>&amp;&amp;</c>).</summary>
        And,

        /// <summary>Logical short-circuit OR (<c>||</c>).</summary>
        Or
    }

    /// <summary>
    /// Combines two predicate expressions targeting <typeparamref name="T"/> into a single lambda.
    /// </summary>
    public static Expression<Func<T, bool>> CombineExpressions<T>(
        Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right,
        CombineOperator op = CombineOperator.Or)
    {
        var param = Expression.Parameter(typeof(T), "x");

        var leftBody = ReplaceParameter(left.Body, left.Parameters[0], param);
        var rightBody = ReplaceParameter(right.Body, right.Parameters[0], param);

        Expression body = op switch
        {
            CombineOperator.And => Expression.AndAlso(leftBody, rightBody),
            CombineOperator.Or => Expression.OrElse(leftBody, rightBody),
            _ => throw new ArgumentOutOfRangeException(nameof(op))
        };

        return Expression.Lambda<Func<T, bool>>(body, param);
    }

    /// <summary>
    /// Rewrites an interface-typed lambda expression to take <paramref name="entityType"/> as its parameter.
    /// </summary>
    public static LambdaExpression ConvertToEntityType(LambdaExpression interfaceLambda, Type entityType)
    {
        var parameter = Expression.Parameter(entityType, "e");
        var body = ReplaceParameter(interfaceLambda.Body, interfaceLambda.Parameters[0], parameter);

        return Expression.Lambda(body!, parameter);
    }

    /// <summary>
    /// Replaces occurrences of parameter <paramref name="from"/> with <paramref name="to"/> inside <paramref name="body"/>.
    /// </summary>
    public static Expression ReplaceParameter(Expression body, ParameterExpression from, ParameterExpression to)
    {
        return new ParameterReplaceVisitor(from, to).Visit(body)!;
    }

    private class ParameterReplaceVisitor : ExpressionVisitor
    {
        private readonly ParameterExpression _from;
        private readonly ParameterExpression _to;

        public ParameterReplaceVisitor(ParameterExpression from, ParameterExpression to)
        {
            _from = from;
            _to = to;
        }

        protected override Expression VisitParameter(ParameterExpression node)
            => node == _from ? _to : base.VisitParameter(node);
    }
}
