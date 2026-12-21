namespace Ramsha.Common.Domain;

/// <summary>
/// Configures default enabled/disabled states for global query filters.
/// </summary>
public class GlobalQueryFilterOptions
{
    /// <summary>Gets the map of filter types to their default initial states.</summary>
    public Dictionary<Type, GlobalQueryFilterState> DefaultStates { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="GlobalQueryFilterOptions"/>.
    /// </summary>
    public GlobalQueryFilterOptions()
    {
        DefaultStates = new Dictionary<Type, GlobalQueryFilterState>();
    }
}
