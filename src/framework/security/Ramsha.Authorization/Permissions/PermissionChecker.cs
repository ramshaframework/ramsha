using System.Security.Claims;
using Ramsha.Security.Claims;

namespace Ramsha.Authorization;

/// <summary>
/// Default <see cref="IPermissionChecker"/> evaluating eligible permission value resolvers
/// against authenticated identities only. Any <see cref="PermissionStatus.Deny"/> short-circuits to denied.
/// </summary>
/// <param name="providerManager">Manager supplying registered permission value resolvers.</param>
/// <param name="definitionStore">Catalog of registered permission definitions.</param>
/// <param name="principalAccessor">Optional accessor supplying the ambient principal.</param>
public class PermissionChecker(
    PermissionProviderResolversManager providerManager,
    IPermissionDefinitionStore definitionStore,
    IPrincipalAccessor? principalAccessor = null) : IPermissionChecker
{
    /// <summary>
    /// Initializes a new instance of <see cref="PermissionChecker"/> without an ambient principal accessor.
    /// Retained for directly constructed/binary consumers.
    /// </summary>
    /// <param name="providers">Manager supplying registered permission value resolvers.</param>
    /// <param name="definitions">Catalog of registered permission definitions.</param>
    public PermissionChecker(PermissionProviderResolversManager providers, IPermissionDefinitionStore definitions)
        : this(providers, definitions, null)
    {
    }

    /// <inheritdoc />
    public Task<bool> IsAssignedAsync(string name)
        => IsAssignedAsync(principalAccessor?.Principal, name);

    /// <inheritdoc />
    public async Task<bool> IsAssignedAsync(ClaimsPrincipal? claimsPrincipal, string permissionName)
    {
        if (claimsPrincipal.FindAuthenticatedUserId() is null)
        {
            return false;
        }

        var permission = await definitionStore.GetPermissionAsync(permissionName);
        if (permission is null)
        {
            return false;
        }

        var allowed = false;
        // Providers receive no unauthenticated identities whose claims could shadow
        // a valid user's identifiers, roles or scope claims.
        var authenticated = new ClaimsPrincipal(claimsPrincipal!.Identities.Where(identity => identity.IsAuthenticated));
        var context = new PermissionResolveContext(permission, authenticated);
        foreach (var provider in providerManager.PermissionResolvers)
        {
            if (ShouldSkipResolver(context.Permission.Providers, provider.GetProviderName()))
            {
                continue;
            }

            var result = await provider.ResolveAsync(context);

            if (result == PermissionStatus.Allow)
            {
                allowed = true;
            }
            else if (result == PermissionStatus.Deny)
            {
                return false;
            }
        }

        return allowed;
    }

    private static bool ShouldSkipResolver(List<string> permissionAllowedProviders, string resolverProviderName)
        => permissionAllowedProviders.Any() && !permissionAllowedProviders.Contains(resolverProviderName);
}
