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
    private async Task<(bool Admin, string Key)> Scope(string provider, string? key)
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
        return (admin, normalized!);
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

    public async Task<List<SettingValueDto>> GetAllAsync(string providerName, string? providerKey)
    {
        var scope = await Scope(providerName, providerKey);
        var result = new List<SettingValueDto>();
        foreach (var definition in await definitions.GetAllAsync())
        {
            if (definition.Providers.Count > 0 && !definition.Providers.Contains(providerName)) continue;
            if (!scope.Admin && (!definition.IsUserEditable || definition.IsEncrypted)) continue;
            result.Add(new(definition.Name, definition.IsEncrypted ? null
                : await manager.GetValueAsync(definition.Name, providerName, scope.Key)) { IsSecret = definition.IsEncrypted });
        }
        return result;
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
