using Microsoft.AspNetCore.Authorization;

namespace Ramsha.Translations.Api;

public static class TranslationsAuthorizationPolicies
{
    public const string Manage = "Ramsha.Translations.Manage";
    public const string ManagementClaim = "ramsha:translations:manage";

    /// <summary>Secure default, overridable by the host with its own admin policy.</summary>
    public static void Configure(AuthorizationOptions options)
    {
        if (options.GetPolicy(Manage) is null)
            options.AddPolicy(Manage, policy => policy.RequireAuthenticatedUser().RequireClaim(ManagementClaim, "true"));
    }
}
