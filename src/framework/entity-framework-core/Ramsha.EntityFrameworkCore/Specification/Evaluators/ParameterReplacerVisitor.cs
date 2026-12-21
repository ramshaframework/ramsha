namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Reusable <see cref="ExpressionVisitor"/> replacing a target parameter with an arbitrary expression.
/// </summary>
public sealed class ParameterReplacerVisitor : ExpressionVisitor
{
    private ParameterExpression _oldParameter;
    private Expression _newExpression;

    /// <summary>
    /// Initializes a new instance of <see cref="ParameterReplacerVisitor"/>.
    /// </summary>
    public ParameterReplacerVisitor(ParameterExpression oldParameter, Expression newExpression)
        => (_oldParameter, _newExpression) = (oldParameter, newExpression);

    internal void Update(ParameterExpression oldParameter, Expression newExpression)
        => (_oldParameter, _newExpression) = (oldParameter, newExpression);

    /// <inheritdoc />
    protected override Expression VisitParameter(ParameterExpression node)
        => node == _oldParameter ? _newExpression : node;
}
