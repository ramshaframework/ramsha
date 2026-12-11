using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Ramsha.Identity.Shared;
using Ramsha.Translations.Shared;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.Tests;

internal static class ModulePermissionTestPolicies
{
    internal static IEnumerable<string> Names(Type type)
        => type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.Name != "GroupName")
            .Select(f => (string)f.GetRawConstantValue()!).Concat(type.GetNestedTypes().SelectMany(Names));

    internal static void Identity(AuthorizationOptions options, bool allowAnonymous = false)
    {
        foreach (var name in Names(typeof(IdentityPermissions)))
            options.AddPolicy(name, p => { if (allowAnonymous) p.RequireAssertion(_ => true);
                else p.RequireAuthenticatedUser().RequireClaim("identity-admin", "true"); });
    }

    internal static void Translations(AuthorizationOptions options)
    {
        foreach (var name in Names(typeof(TranslationsPermissions)))
            options.AddPolicy(name, p => p.RequireAuthenticatedUser().RequireClaim("translation-manager", "true"));
    }

    internal static void Settings(AuthorizationOptions options)
    {
        foreach (var name in Names(typeof(SettingsManagementPermissions)))
            options.AddPolicy(name, p => p.RequireAuthenticatedUser().RequireClaim("settings-admin", "true"));
    }
}
