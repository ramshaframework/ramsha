namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Configuration options controlling global unit-of-work behavior.
/// </summary>
public class GlobalUnitOfWorkOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether global unit-of-work handling is enabled.
    /// </summary>
    public bool IsEnabled { get; set; }
}
