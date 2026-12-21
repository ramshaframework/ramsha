namespace Ramsha;

/// <summary>
/// Provides access to the current Ramsha host environment name.
/// </summary>
public interface IRamshaHostEnvironment
{
    /// <summary>Gets or sets the hosting environment name (for example, Development or Production).</summary>
    string? EnvironmentName { get; set; }
}

/// <summary>
/// Default implementation of <see cref="IRamshaHostEnvironment"/>.
/// </summary>
public class RamshaHostEnvironment : IRamshaHostEnvironment
{
    /// <inheritdoc />
    public string? EnvironmentName { get; set; }
}
