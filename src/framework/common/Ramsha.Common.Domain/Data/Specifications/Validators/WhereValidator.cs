namespace Ramsha.Common.Domain;

/// <summary>
/// Validates specification <c>Where</c> predicates against a single entity instance.
/// </summary>
public class WhereValidator : IValidator
{
    private WhereValidator()
    {
    }

    /// <summary>Gets the singleton validator instance.</summary>
    public static WhereValidator Instance { get; } = new WhereValidator();

    /// <inheritdoc />
    public bool IsValid<T>(T entity, ISpecification<T> specification)
    {
        if (specification is Specification<T> spec)
        {
            if (spec.OneOrManyWhereExpressions.IsEmpty)
            {
                return true;
            }

            if (spec.OneOrManyWhereExpressions.SingleOrDefault is { } whereExpression)
            {
                return whereExpression.FilterFunc(entity);
            }

            foreach (var whereExpr in spec.OneOrManyWhereExpressions.List)
            {
                if (whereExpr.FilterFunc(entity) == false)
                {
                    return false;
                }
            }

            return true;
        }

        foreach (var whereExpr in specification.WhereExpressions)
        {
            if (whereExpr.FilterFunc(entity) == false)
            {
                return false;
            }
        }

        return true;
    }
}
