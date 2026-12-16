using Microsoft.Extensions.DependencyInjection;
using Ramsha.SettingsManagement.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Contracts;

namespace Ramsha.SettingsManagement.Api;

[Authorize]
[SettingsApiExceptionFilter]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SettingsController(ISettingsService service) : RamshaApiController
{
    [HttpDelete("{settingName}")]
    public Task DeleteAsync(string settingName, string providerName, string? providerKey)
    {
        return service.DeleteAsync(settingName, providerName, providerKey);
    }

    [HttpGet]
    public Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName = null, bool includeChildren = false)
    {
        return service.GetAllAsync(providerName, providerKey, groupName, includeChildren);
    }

    [HttpGet("targets")]
    public Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(
        [FromServices] ISettingManagementTargetService targets, string providerName, string? search = null,
        string? parentProviderKey = null, SettingManagementOperation operation = SettingManagementOperation.Read,
        CancellationToken cancellationToken = default)
        => targets.GetTargetsAsync(providerName, new(search, parentProviderKey, operation), cancellationToken);

    [HttpGet("providers")]
    public Task<IReadOnlyList<SettingManagementProviderDto>> GetProvidersAsync() => service.GetProvidersAsync();

    [HttpGet("editor")]
    public Task<SettingEditorDto> GetEditorAsync(string providerName, string? providerKey, string? groupName = null, bool includeChildren = false)
        => service.GetEditorAsync(providerName, providerKey, groupName, includeChildren);

    [HttpGet("groups")]
    public Task<List<SettingGroupDto>> GetGroupsAsync(string providerName, string? providerKey)
        => service.GetGroupsAsync(providerName, providerKey);

    [HttpGet("groups/{groupName}/definitions")]
    public Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey, bool includeChildren = false)
        => service.GetDefinitionsAsync(groupName, providerName, providerKey, includeChildren);

    [HttpGet("{settingName}/effective")]
    public Task<SettingEffectiveValueDto> GetEffectiveAsync(string settingName, string providerName, string? providerKey,
        string? contextProviderName = null, string? contextProviderKey = null, CancellationToken cancellationToken = default)
        => service.GetEffectiveAsync(settingName, providerName, providerKey,
            contextProviderName is null && contextProviderKey is null ? null
                : new SettingEffectiveContext(contextProviderName ?? string.Empty, contextProviderKey), cancellationToken);

    [HttpGet("{settingName}/options")]
    public Task<SettingOptionsPageDto> GetOptionsAsync(string settingName, string providerName, string? providerKey,
        string? search = null, int skip = 0, int take = 50, CancellationToken cancellationToken = default)
        => service.GetOptionsAsync(settingName, providerName, providerKey, search, skip, take, cancellationToken);

    // Read-only batch lookup; POST keeps potentially large selected-ID arrays out of the URL.
    [HttpPost("{settingName}/options/lookup")]
    public Task<IReadOnlyList<SettingOptionDto>> LookupOptionsAsync(string settingName, [FromQuery] string providerName,
        [FromQuery] string? providerKey, [FromBody] System.Text.Json.JsonElement[] values, CancellationToken cancellationToken = default)
        => service.LookupOptionsAsync(settingName, providerName, providerKey, values, cancellationToken);

    [HttpGet("{settingName}")]
    public Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey)
    {
        return service.GetValueAsync(settingName, providerName, providerKey);
    }

    [HttpPost("{settingName}")]
    public Task SetAsync(string settingName, SetSettingInfo dto)
    {
        return service.SetAsync(settingName, dto);
    }
}
