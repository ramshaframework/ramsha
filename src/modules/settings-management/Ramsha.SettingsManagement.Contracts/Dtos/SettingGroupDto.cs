namespace Ramsha.SettingsManagement.Contracts;

public record SettingGroupDto(string Name, string? DisplayName, string? Description, int SettingCount);

/// <summary>Authorized definition metadata, not effective runtime values. Secret defaults are always omitted.</summary>
public record SettingDefinitionDto(
    string Name, string? GroupName, string ValueType, object? DefaultValue, string? Description,
    bool IsSecret, bool IsVisibleToClients, bool IsUserEditable, IReadOnlyList<string> Providers);
