using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Ramsha.Authorization;

/// <summary>
/// Authorization policy provider that dynamically creates authenticated permission policies
/// for any registered permission name not already defined statically.
/// </summary>
/// <param name="options">Configured ASP.NET Core authorization options.</param>
/// <param name="definitionStore">Catalog of registered permission definitions.</param>
public class RamshaAuthorizationPolicyProvider(
    IOptions<AuthorizationOptions> options,
    IPermissionDefinitionStore definitionStore)
    : DefaultAuthorizationPolicyProvider(options)
{
    /// <inheritdoc />
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        var policy = await base.GetPolicyAsync(policyName);
        if (policy is not null)
        {
            return policy;
        }

        var permission = await definitionStore.GetPermissionAsync(policyName);
        if (permission is not null)
        {
            policy = new AuthorizationPolicyBuilder(Array.Empty<string>())
                .AddRequirements(new PermissionAuthorizationRequirement(policyName))
                .RequireAuthenticatedUser()
                .Build();
        }

        return policy;
    }
}
