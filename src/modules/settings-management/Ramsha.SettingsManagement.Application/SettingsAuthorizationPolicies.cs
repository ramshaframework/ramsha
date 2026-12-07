using Microsoft.AspNetCore.Authorization;

namespace Ramsha.SettingsManagement.Application;

public static class SettingsAuthorizationPolicies
{
    public const string Manage = "Ramsha.Settings.Manage";
    public const string ManagementClaim = "ramsha:settings:manage";
    public static void Configure(AuthorizationOptions options)
    {
        if (options.GetPolicy(Manage) is null)
            options.AddPolicy(Manage, policy => policy.RequireAuthenticatedUser().RequireClaim(ManagementClaim, "true"));
    }
}
