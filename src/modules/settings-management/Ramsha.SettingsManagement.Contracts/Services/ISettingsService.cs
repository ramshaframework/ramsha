namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Application service contract for querying, editing, and resetting scoped settings.
/// </summary>
public interface ISettingsService
{
    /// <summary>Resolves the effective value and provenance for a setting in a target scope.</summary>
    Task<SettingEffectiveValueDto> GetEffectiveAsync(
        string settingName,
        string providerName,
        string? providerKey,
        SettingEffectiveContext? context = null,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Effective target reads are not supported.");

    /// <summary>Gets the current non-secret value of a setting.</summary>
    Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey);

    /// <summary>Gets all readable settings for the specified provider scope.</summary>
    Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey);

    /// <summary>Gets all readable settings for the specified provider scope and optional group.</summary>
    Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName)
        => groupName is null
            ? GetAllAsync(providerName, providerKey)
            : throw new NotSupportedException("This settings service does not support groups.");

    /// <summary>Gets setting groups containing readable entries for the target scope.</summary>
    Task<List<SettingGroupDto>> GetGroupsAsync(string providerName, string? providerKey)
        => throw new NotSupportedException("This settings service does not support groups.");

    /// <summary>Gets readable setting definitions belonging to a group.</summary>
    Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey)
        => throw new NotSupportedException("This settings service does not support groups.");

    /// <summary>Gets readable settings for a group, optionally including descendant groups.</summary>
    Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName, bool includeChildren)
        => !includeChildren
            ? GetAllAsync(providerName, providerKey, groupName)
            : throw new NotSupportedException("This settings service does not support descendants.");

    /// <summary>Gets readable setting definitions for a group, optionally including descendant groups.</summary>
    Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey, bool includeChildren)
        => !includeChildren
            ? GetDefinitionsAsync(groupName, providerName, providerKey)
            : throw new NotSupportedException("This settings service does not support descendants.");

    /// <summary>Lists management providers visible to the caller.</summary>
    Task<IReadOnlyList<SettingManagementProviderDto>> GetProvidersAsync()
        => throw new NotSupportedException("Provider discovery is not supported.");

    /// <summary>Builds the editor payload containing groups, definitions, overrides, and permissions.</summary>
    Task<SettingEditorDto> GetEditorAsync(string providerName, string? providerKey, string? groupName = null, bool includeChildren = false)
        => throw new NotSupportedException("The settings editor is not supported.");

    /// <summary>Returns a page of selectable options for a setting.</summary>
    Task<SettingOptionsPageDto> GetOptionsAsync(
        string settingName,
        string providerName,
        string? providerKey,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Setting options are not supported.");

    /// <summary>Looks up display metadata for selected option values.</summary>
    Task<IReadOnlyList<SettingOptionDto>> LookupOptionsAsync(
        string settingName,
        string providerName,
        string? providerKey,
        IReadOnlyList<System.Text.Json.JsonElement> values,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Setting option lookup is not supported.");

    /// <summary>Creates, updates, or resets a setting override.</summary>
    Task SetAsync(string settingName, SetSettingInfo dto);

    /// <summary>Deletes a setting override for the target provider scope.</summary>
    Task DeleteAsync(string settingName, string providerName, string? providerKey);
}
