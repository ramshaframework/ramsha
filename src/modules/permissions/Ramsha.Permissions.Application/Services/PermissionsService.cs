
using Ramsha.Authorization;
using Ramsha.Common.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Application;

public class PermissionsService(
    IPermissionManager permissionManager,
    IPermissionDefinitionManager definitionManager,
    PermissionProviderResolversManager providerResolversManager) : RamshaService, IPermissionsService
{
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
        var defs = await definitionManager.GetPermissionsAsync();
        // An empty definition list means unrestricted, not "no providers".
        // Expand only in the response; do not turn the cached definition into a
        // fixed allowlist or share its mutable list with API consumers.
        List<string>? allProviders = null;
        return defs.Select(x => new PermissionDefinitionDto(
            x.Name,
            x.GroupName,
            x.Description,
            x.Providers.Count > 0
                ? new List<string>(x.Providers)
                : new List<string>(allProviders ??= providerResolversManager.PermissionResolvers
                    .Select(provider => provider.GetProviderName()).ToList())))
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
}
