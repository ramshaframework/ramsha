namespace Ramsha.SettingsManagement.Contracts;

public record SettingGroupDto(string Name, string? DisplayName, string? Description, int SettingCount)
{
    public string? ParentName { get; init; }
    /// <summary>Authorized settings in this group and all descendants; SettingCount remains direct-only.</summary>
    public int TotalSettingCount { get; init; }
}

/// <summary>Authorized definition metadata, not effective runtime values. Secret defaults are always omitted.</summary>
public record SettingDefinitionDto(
    string Name, string? GroupName, string ValueType, object? DefaultValue, string? Description,
    bool IsSecret, bool IsVisibleToClients, bool IsUserEditable, IReadOnlyList<string> Providers)
{
    public string? DisplayName { get; init; }
    public SettingOptionsDto? Options { get; init; }
    public bool ShowInSettingsEditor { get; init; } = true;
    /// <summary>Null means the existing default editor; unknown keys require read-only fallback.</summary>
    public string? Editor { get; init; }
}
