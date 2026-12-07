using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

public interface ISettingsService
{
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

    Task SetAsync(string settingName, SetSettingInfo dto);

    Task DeleteAsync(string settingName, string providerName, string? providerKey);
}
