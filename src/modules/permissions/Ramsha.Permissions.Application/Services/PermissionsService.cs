
using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Common.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Application;

public class PermissionsService(
    IPermissionManager permissionManager,
    IPermissionDefinitionManager definitionManager,
    PermissionProviderResolversManager providerResolversManager,
    IServiceProvider? localizationServices) : RamshaService, IPermissionsService
{
    // Retain the original constructor for existing callers and compiled integrations.
    public PermissionsService(IPermissionManager permissionManager, IPermissionDefinitionManager definitionManager,
        PermissionProviderResolversManager providerResolversManager)
        : this(permissionManager, definitionManager, providerResolversManager, null) { }

    public async Task<IRamshaResult> AssignAsync(string permissionName, string providerName, string providerKey)
    {
        return await permissionManager.AssignAsync(permissionName, providerName, providerKey);
    }

    public async Task<RamshaResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey)
    {
        return await permissionManager.GetAllAsync(providerName, providerKey);
    }

    public async Task<RamshaResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey)
    {
        return await permissionManager.GetAsync(permissionName, providerName, providerKey);

    }

    public async Task<IReadOnlyList<PermissionDefinitionDto>> GetDefinitionsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var defs = await definitionManager.GetPermissionsAsync();
        var groups = (await definitionManager.GetGroupsAsync()).ToDictionary(g => g.Name, StringComparer.Ordinal);
        // Resolve per response, not while building the singleton definition catalog.
        var services = localizationServices ?? ServiceProvider ?? NoLocalizationServices.Instance;
        string? Text(ILocalizableString? text, string? literal) => text?.Localize(services) ?? literal;
        var groupDescriptions = groups.ToDictionary(g => g.Key,
            g => Text(g.Value.LocalizableDescription, g.Value.Description), StringComparer.Ordinal);
        var groupNames = groups.ToDictionary(g => g.Key,
            g => Text(g.Value.LocalizableDisplayName, g.Value.DisplayName), StringComparer.Ordinal);
        // An empty definition list means unrestricted, not "no providers".
        // Expand only in the response; do not turn the cached definition into a
        // fixed allowlist or share its mutable list with API consumers.
        List<string>? allProviders = null;
        return defs.Select(x => new PermissionDefinitionDto(
            x.Name,
            x.GroupName,
            Text(x.LocalizableDescription, x.Description),
            x.Providers.Count > 0
                ? new List<string>(x.Providers)
                : new List<string>(allProviders ??= providerResolversManager.PermissionResolvers
                    .Select(provider => provider.GetProviderName()).ToList()))
            {
                DisplayName = Text(x.LocalizableDisplayName, x.DisplayName),
                GroupDisplayName = groupNames.GetValueOrDefault(x.GroupName),
                GroupDescription = groupDescriptions.GetValueOrDefault(x.GroupName)
            })
            .ToList();
    }

    public Task<IRamshaResult> UpdateAsync(UpdatePermissionsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return permissionManager.UpdateAsync(request.ProviderName, request.ProviderKey, request.Permissions, cancellationToken);
    }

    public async Task<IRamshaResult> RevokeAsync(string permissionName, string providerName, string providerKey)
    {
        return await permissionManager.RevokeAsync(permissionName, providerName, providerKey);

    }
    // Source-compatible construction without a DI provider still returns localization keys.
    private sealed class NoLocalizationServices : IServiceProvider
    {
        public static readonly NoLocalizationServices Instance = new();
        public object? GetService(Type serviceType) => null;
    }

}
