using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.Common.Application;
using Ramsha.Security.Claims;
using Ramsha.Security.Users;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.SettingsManagement.Application;

/// <summary>Authorizes every entry point, including non-HTTP calls. Domain managers remain trusted server APIs.</summary>
public class SettingsService(ISettingManager manager, ISettingDefinitionStore definitions,
    ICurrentUser currentUser, IPrincipalAccessor principal, IAuthorizationService authorization,
    IOptions<SettingsManagementOptions> options, IServiceProvider services) : RamshaService, ISettingsService
{
    private async Task<(bool Admin, string Key, ISettingManagerResolver Resolver)> Scope(string provider, string? key)
    {
        var user = principal.Principal ?? new ClaimsPrincipal();
        if (user.Identity?.IsAuthenticated != true)
            throw new RamshaErrorException((RamshaResultStatus)401, "Authentication is required.");
        var admin = (await authorization.AuthorizeAsync(user, null, SettingsAuthorizationPolicies.Manage)).Succeeded;
        SettingProviderScope.Validate(provider, key);
        if (!admin && provider != "U")
            throw new RamshaErrorException((RamshaResultStatus)403, "You cannot manage this settings scope.");
        var resolver = options.Value.ManagerResolvers
            .Select(type => (ISettingManagerResolver)services.GetRequiredService(type))
            .SingleOrDefault(resolver => resolver.GetProviderName() == provider)
            ?? throw new RamshaErrorException((RamshaResultStatus)400, "Unknown setting management provider.");
        var normalized = resolver.NormalizeProviderKey(key);
        SettingProviderScope.Validate(provider, normalized);
        if (!admin && (string.IsNullOrWhiteSpace(currentUser.Id) || normalized != currentUser.Id))
            throw new RamshaErrorException((RamshaResultStatus)403, "You cannot manage this settings scope.");
        return (admin, normalized!, resolver);
    }

    private async Task<SettingDefinition> Definition(string name, string provider, bool admin)
    {
        var definition = await definitions.FindAsync(name)
            ?? throw new RamshaErrorException((RamshaResultStatus)404, "Setting definition not found.");
        if (!admin && (!definition.IsUserEditable || definition.IsEncrypted))
            throw new RamshaErrorException((RamshaResultStatus)403, "This setting is not self-editable.");
        if (definition.Providers.Count > 0 && !definition.Providers.Contains(provider))
            throw new RamshaErrorException((RamshaResultStatus)400, "Provider is not allowed for this setting.");
        return definition;
    }

    public async Task DeleteAsync(string settingName, string providerName, string? providerKey)
    {
        var scope = await Scope(providerName, providerKey);
        await Definition(settingName, providerName, scope.Admin);
        await manager.DeleteAsync(settingName, providerName, scope.Key);
    }

    private static bool CanRead(SettingDefinition definition, string providerName, bool admin)
        => (definition.Providers.Count == 0 || definition.Providers.Contains(providerName))
            && (admin || (definition.IsUserEditable && !definition.IsEncrypted));

    private async Task RequireGroup(string groupName)
    {
        if (string.IsNullOrWhiteSpace(groupName) || groupName.Length > 192)
            throw new RamshaErrorException((RamshaResultStatus)400, "Invalid setting group name.");
        if (await definitions.FindGroupAsync(groupName) is null)
            throw new RamshaErrorException((RamshaResultStatus)404, "Setting group not found.");
    }

    public Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey)
        => GetAllAsync(providerName, providerKey, null);

    public Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName)
        => GetAllAsync(providerName, providerKey, groupName, false);

    public async Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey, string? groupName, bool includeChildren)
    {
        var scope = await Scope(providerName, providerKey);
        if (includeChildren && groupName is null)
            throw new RamshaErrorException((RamshaResultStatus)400, "includeChildren requires a groupName.");
        if (groupName is not null) await RequireGroup(groupName);
        var selected = groupName is null ? await definitions.GetAllAsync()
            : includeChildren ? await definitions.GetByGroupAsync(groupName, true) : await definitions.GetByGroupAsync(groupName);
        var allowed = selected.Where(d => CanRead(d, providerName, scope.Admin)).ToArray();
        var batchValues = scope.Resolver is IBatchSettingManagerResolver batch && allowed.Length > 0
            ? await batch.GetValuesAsync(allowed, scope.Key) : null;
        var result = new List<SettingValueDto>();
        foreach (var definition in allowed)
        {
            // Exact-scope presence is independent from defaults; secrets never need to be decrypted here.
            object? stored = null;
            bool hasOverride;
            if (batchValues is not null) hasOverride = batchValues.TryGetValue(definition.Name, out stored);
            else
            {
                stored = definition.IsEncrypted ? null : await scope.Resolver.GetValueAsync(definition, scope.Key);
                hasOverride = definition.IsEncrypted
                    ? await scope.Resolver.HasValueAsync(definition, scope.Key) : stored is not null;
            }
            result.Add(new(definition.Name, definition.IsEncrypted ? null : stored ?? definition.DefaultValue)
            {
                IsSecret = definition.IsEncrypted, GroupName = definition.GroupName, HasOverride = hasOverride
            });
        }
        return result;
    }

    public async Task<List<SettingGroupDto>> GetGroupsAsync(string providerName, string? providerKey)
    {
        var scope = await Scope(providerName, providerKey);
        var all = await definitions.GetAllAsync();
        var result = new List<SettingGroupDto>();
        var groups = await definitions.GetGroupsAsync();
        SettingGroupHierarchy.Validate(groups);
        foreach (var group in groups)
        {
            var subtree = SettingGroupHierarchy.SelectNames(groups, group.Name, true);
            var count = all.Count(d => d.GroupName == group.Name && CanRead(d, providerName, scope.Admin));
            var total = all.Count(d => d.GroupName is not null && subtree.Contains(d.GroupName) && CanRead(d, providerName, scope.Admin));
            // Keep accessible ancestors for tree navigation without disclosing inaccessible branches.
            if (total > 0) result.Add(new(group.Name, group.LocalizableDisplayName?.Localize(services) ?? group.DisplayName, group.LocalizableDescription?.Localize(services) ?? group.Description, count)
            { ParentName = group.ParentName, TotalSettingCount = total });
        }
        return result;
    }

    public Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey)
        => GetDefinitionsAsync(groupName, providerName, providerKey, false);

    public async Task<List<SettingDefinitionDto>> GetDefinitionsAsync(string groupName, string providerName, string? providerKey, bool includeChildren)
    {
        var scope = await Scope(providerName, providerKey);
        await RequireGroup(groupName);
        var selected = includeChildren ? await definitions.GetByGroupAsync(groupName, true) : await definitions.GetByGroupAsync(groupName);
        return selected.Where(d => CanRead(d, providerName, scope.Admin))
            .Select(d => new SettingDefinitionDto(d.Name, d.GroupName, d.ValueType.FullName ?? d.ValueType.Name,
                d.IsEncrypted ? null : d.DefaultValue, d.LocalizableDescription?.Localize(services) ?? d.Description, d.IsEncrypted, d.IsVisibleToClients,
                d.IsUserEditable, d.Providers.ToArray())
            { DisplayName = d.LocalizableDisplayName?.Localize(services) ?? d.DisplayName }).ToList();
    }

    public async Task<object?> GetValueAsync(string settingName, string providerName, string? providerKey)
    {
        var scope = await Scope(providerName, providerKey);
        var definition = await Definition(settingName, providerName, scope.Admin);
        // Secrets are write-only at the application boundary, even for administrators.
        return definition.IsEncrypted ? null : await manager.GetValueAsync(settingName, providerName, scope.Key);
    }

    public async Task SetAsync(string settingName, SetSettingInfo dto)
    {
        var scope = await Scope(dto.ProviderName, dto.ProviderKey);
        await Definition(settingName, dto.ProviderName, scope.Admin);
        await manager.SetAsync(settingName, dto.SettingValue?.GetRawText(), dto.ProviderName, scope.Key);
    }
}
