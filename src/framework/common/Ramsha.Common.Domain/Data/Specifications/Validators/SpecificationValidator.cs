namespace Ramsha.Common.Domain;

/// <summary>
/// Validates entity instances against specifications using a pipeline of <see cref="IValidator"/> instances.
/// </summary>
public class SpecificationValidator : ISpecificationValidator
{
    /// <summary>
    /// Gets the default shared validator instance.
    /// </summary>
    public static SpecificationValidator Default { get; } = new SpecificationValidator();

    /// <summary>Gets the ordered validators applied during validation.</summary>
    protected List<IValidator> Validators { get; }

    /// <summary>Initializes a new instance using the default validators.</summary>
    public SpecificationValidator()
    {
        Validators =
        [
            WhereValidator.Instance,
            SearchValidator.Instance
        ];
    }

    /// <summary>Initializes a new instance using custom validators.</summary>
    public SpecificationValidator(IEnumerable<IValidator> validators)
    {
        Validators = validators.ToList();
    }

    /// <inheritdoc />
    public virtual bool IsValid<T>(T entity, ISpecification<T> specification)
    {
        foreach (var partialValidator in Validators)
        {
            if (partialValidator.IsValid(entity, specification) == false)
            {
                return false;
            }
        }

        return true;
    }
}
