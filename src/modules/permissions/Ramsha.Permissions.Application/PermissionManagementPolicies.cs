using Microsoft.AspNetCore.Authorization;

namespace Ramsha.Permissions.Application;

public static class PermissionManagementPolicies
{
    public const string Manage = "Ramsha.Permissions.Manage";
    public const string ManagementClaim = "ramsha:permissions:manage";

    public static void Configure(AuthorizationOptions options)
    {
        if (options.GetPolicy(Manage) is null)
            options.AddPolicy(Manage, policy => policy.RequireAuthenticatedUser().RequireClaim(ManagementClaim, "true"));
    }
}
