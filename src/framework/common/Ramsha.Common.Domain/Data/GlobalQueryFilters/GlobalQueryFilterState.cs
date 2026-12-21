namespace Ramsha.Common.Domain;

/// <summary>
/// Mutable enabled/disabled state snapshot for a global query filter.
/// </summary>
public class GlobalQueryFilterState
{
    /// <summary>Gets or sets whether the filter is enabled.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Initializes a new instance of <see cref="GlobalQueryFilterState"/>.
    /// </summary>
    public GlobalQueryFilterState(bool isEnabled)
    {
        IsEnabled = isEnabled;
    }

    /// <summary>Creates a shallow copy of this state instance.</summary>
    public GlobalQueryFilterState Clone()
    {
        return new GlobalQueryFilterState(IsEnabled);
    }
}
