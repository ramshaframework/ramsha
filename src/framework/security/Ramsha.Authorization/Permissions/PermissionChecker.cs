using System.Security.Claims;
using Ramsha.Security.Claims;


namespace Ramsha.Authorization;

public class PermissionChecker(
        PermissionProviderResolversManager providerManager,
        IPermissionDefinitionStore definitionStore,
        IPrincipalAccessor? principalAccessor = null) : IPermissionChecker
{
    // Keep the original constructor for directly constructed/binary consumers.
    public PermissionChecker(PermissionProviderResolversManager providers, IPermissionDefinitionStore definitions)
        : this(providers, definitions, null) { }

    public Task<bool> IsAssignedAsync(string name)
        => IsAssignedAsync(principalAccessor?.Principal, name);

    public async Task<bool> IsAssignedAsync(ClaimsPrincipal? claimsPrincipal, string permissionName)
    {
        if (claimsPrincipal.FindAuthenticatedUserId() is null)
            return false;


        var permission = await definitionStore.GetPermissionAsync(permissionName);
        if (permission is null)
            return false;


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

    private bool ShouldSkipResolver(List<string> permissionAllowedProviders, string resolverProviderName)
    => permissionAllowedProviders.Any() &&
                !permissionAllowedProviders.Contains(resolverProviderName);



}
