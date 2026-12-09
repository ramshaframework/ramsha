namespace Ramsha.SettingsManagement.Contracts;

public sealed record SettingManagementProviderDto(string Name);

/// <summary>Exact target overrides only, not current-user runtime or inherited values.</summary>
public sealed record SettingEditorDto(string ProviderName, string ProviderKey,
    IReadOnlyList<SettingGroupDto> Groups, IReadOnlyList<SettingEditorItemDto> Settings);

public sealed record SettingEditorItemDto(SettingDefinitionDto Definition, object? OverrideValue,
    bool HasOverride, bool CanEdit, bool CanReset);
