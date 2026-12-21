namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Metadata describing a setting group and its visible setting counts.
/// </summary>
public record SettingGroupDto(string Name, string? DisplayName, string? Description, int SettingCount)
{
    /// <summary>Gets the optional parent group name.</summary>
    public string? ParentName { get; init; }

    /// <summary>Authorized settings in this group and all descendants; SettingCount remains direct-only.</summary>
    public int TotalSettingCount { get; init; }
}

/// <summary>
/// Authorized definition metadata, not effective runtime values. Secret defaults are always omitted.
/// </summary>
public record SettingDefinitionDto(
    string Name,
    string? GroupName,
    string ValueType,
    object? DefaultValue,
    string? Description,
    bool IsSecret,
    bool IsVisibleToClients,
    bool IsUserEditable,
    IReadOnlyList<string> Providers)
{
    /// <summary>Gets the localized display name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Gets optional selectable choice metadata for the setting.</summary>
    public SettingOptionsDto? Options { get; init; }

    /// <summary>Gets whether the setting should appear in the settings editor UI.</summary>
    public bool ShowInSettingsEditor { get; init; } = true;

    /// <summary>Null means the existing default editor; unknown keys require read-only fallback.</summary>
    public string? Editor { get; init; }
}
