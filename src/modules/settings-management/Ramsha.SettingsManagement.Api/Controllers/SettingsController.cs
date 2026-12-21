using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Contracts;

namespace Ramsha.SettingsManagement.Api;

/// <summary>
/// API controller exposing authorized endpoints for browsing, reading, updating, and resetting settings.
/// </summary>
[Authorize]
[SettingsApiExceptionFilter]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SettingsController(ISettingsService service) : RamshaApiController
{
    /// <summary>Deletes an override for a setting in the specified provider scope.</summary>
    [HttpDelete("{settingName}")]
    public Task DeleteAsync(string settingName, string providerName, string? providerKey)
    {
        return service.DeleteAsync(settingName, providerName, providerKey);
    }

    /// <summary>Returns all readable settings for the specified provider scope and optional group.</summary>
    [HttpGet]
    public Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName = null, bool includeChildren = false)
    {
        return service.GetAllAsync(providerName, providerKey, groupName, includeChildren);
    }

    /// <summary>Discovers selectable targets for a settings management provider.</summary>
    [HttpGet("targets")]
    public Task<IReadOnlyList<SettingTargetOptionDto>> GetTargetsAsync(
        [FromServices] ISettingManagementTargetService targets,
        string providerName,
        string? search = null,
        string? parentProviderKey = null,
        SettingManagementOperation operation = SettingManagementOperation.Read,
        CancellationToken cancellationToken = default)
        => targets.GetTargetsAsync(providerName, new(search, parentProviderKey, operation), cancellationToken);

    /// <summary>Lists management providers accessible to the current caller.</summary>
    [HttpGet("providers")]
    public Task<IReadOnlyList<SettingManagementProviderDto>> GetProvidersAsync()
        => service.GetProvidersAsync();

    /// <summary>Returns groups, definitions, exact overrides, and edit/reset flags for the settings editor.</summary>
    [HttpGet("editor")]
    public Task<SettingEditorDto> GetEditorAsync(string providerName, string? providerKey, string? groupName = null, bool includeChildren = false)
        => service.GetEditorAsync(providerName, providerKey, groupName, includeChildren);

    /// <summary>Returns setting groups visible within the specified provider scope.</summary>
    [HttpGet("groups")]
    public Task<List<SettingGroupDto>> GetGroupsAsync(string providerName, string? providerKey)
        => service.GetGroupsAsync(providerName, providerKey);

    /// <summary>Returns setting definitions belonging to a group.</summary>
    [HttpGet("groups/{groupName}/definitions")]
    public Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey, bool includeChildren = false)
        => service.GetDefinitionsAsync(groupName, providerName, providerKey, includeChildren);

    /// <summary>Returns the effective value and provenance for a setting in the target scope.</summary>
    [HttpGet("{settingName}/effective")]
    public Task<SettingEffectiveValueDto> GetEffectiveAsync(
        string settingName,
        string providerName,
        string? providerKey,
        string? contextProviderName = null,
        string? contextProviderKey = null,
        CancellationToken cancellationToken = default)
        => service.GetEffectiveAsync(
            settingName,
            providerName,
            providerKey,
            contextProviderName is null && contextProviderKey is null
                ? null
                : new SettingEffectiveContext(contextProviderName ?? string.Empty, contextProviderKey),
            cancellationToken);

    /// <summary>Returns a page of selectable options for a setting.</summary>
    [HttpGet("{settingName}/options")]
    public Task<SettingOptionsPageDto> GetOptionsAsync(
        string settingName,
        string providerName,
        string? providerKey,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
        => service.GetOptionsAsync(settingName, providerName, providerKey, search, skip, take, cancellationToken);

    /// <summary>Looks up display metadata for a batch of selected option values.</summary>
    // Read-only batch lookup; POST keeps potentially large selected-ID arrays out of the URL.
    [HttpPost("{settingName}/options/lookup")]
    public Task<IReadOnlyList<SettingOptionDto>> LookupOptionsAsync(
        string settingName,
        [FromQuery] string providerName,
        [FromQuery] string? providerKey,
        [FromBody] System.Text.Json.JsonElement[] values,
        CancellationToken cancellationToken = default)
        => service.LookupOptionsAsync(settingName, providerName, providerKey, values, cancellationToken);

    /// <summary>Gets the current non-secret value of a setting.</summary>
    [HttpGet("{settingName}")]
    public Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey)
    {
        return service.GetValueAsync(settingName, providerName, providerKey);
    }

    /// <summary>Updates or resets a setting value in the specified provider scope.</summary>
    [HttpPost("{settingName}")]
    public Task SetAsync(string settingName, SetSettingInfo dto)
    {
        return service.SetAsync(settingName, dto);
    }
}
