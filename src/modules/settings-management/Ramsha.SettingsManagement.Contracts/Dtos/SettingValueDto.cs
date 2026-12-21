namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Setting value DTO returned for a specific provider scope.
/// </summary>
public record SettingValueDto(string Name, object? Value)
{
    /// <summary>Gets the optional group name containing this setting.</summary>
    public string? GroupName { get; init; }

    /// <summary>True only for a value in the requested provider scope, not the definition default.</summary>
    public bool HasOverride { get; init; }

    /// <summary>Gets whether the setting stores a write-only encrypted secret.</summary>
    public bool IsSecret { get; init; }
}
