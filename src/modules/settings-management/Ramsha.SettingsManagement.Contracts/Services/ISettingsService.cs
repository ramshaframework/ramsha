using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

public interface ISettingsService
{
    Task<SettingEffectiveValueDto> GetEffectiveAsync(string settingName, string providerName, string? providerKey,
        SettingEffectiveContext? context = null, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Effective target reads are not supported.");

    Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey);

    Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey);

    Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName)
        => groupName is null ? GetAllAsync(providerName, providerKey)
            : throw new NotSupportedException("This settings service does not support groups.");

    Task<List<SettingGroupDto>> GetGroupsAsync(string providerName, string? providerKey)
        => throw new NotSupportedException("This settings service does not support groups.");

    Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey)
        => throw new NotSupportedException("This settings service does not support groups.");

    Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName, bool includeChildren)
        => !includeChildren ? GetAllAsync(providerName, providerKey, groupName)
            : throw new NotSupportedException("This settings service does not support descendants.");

    Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey, bool includeChildren)
        => !includeChildren ? GetDefinitionsAsync(groupName, providerName, providerKey)
            : throw new NotSupportedException("This settings service does not support descendants.");

    Task<IReadOnlyList<SettingManagementProviderDto>> GetProvidersAsync()
        => throw new NotSupportedException("Provider discovery is not supported.");
    Task<SettingEditorDto> GetEditorAsync(string providerName, string? providerKey, string? groupName = null, bool includeChildren = false)
        => throw new NotSupportedException("The settings editor is not supported.");

    Task<SettingOptionsPageDto> GetOptionsAsync(string settingName, string providerName, string? providerKey,
        string? search = null, int skip = 0, int take = 50, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Setting options are not supported.");

    Task<IReadOnlyList<SettingOptionDto>> LookupOptionsAsync(string settingName, string providerName,
        string? providerKey, IReadOnlyList<System.Text.Json.JsonElement> values, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Setting option lookup is not supported.");

    Task SetAsync(string settingName, SetSettingInfo dto);

    Task DeleteAsync(string settingName, string providerName, string? providerKey);
}
