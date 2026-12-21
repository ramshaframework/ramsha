namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// DTO identifying an available settings management provider.
/// </summary>
public sealed record SettingManagementProviderDto(string Name);

/// <summary>
/// Exact target overrides only, not current-user runtime or inherited values.
/// </summary>
public sealed record SettingEditorDto(
    string ProviderName,
    string ProviderKey,
    IReadOnlyList<SettingGroupDto> Groups,
    IReadOnlyList<SettingEditorItemDto> Settings);

/// <summary>
/// Editor row combining a setting definition with its exact override value and caller permissions.
/// </summary>
public sealed record SettingEditorItemDto(
    SettingDefinitionDto Definition,
    object? OverrideValue,
    bool HasOverride,
    bool CanEdit,
    bool CanReset);
