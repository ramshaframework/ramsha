using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Ramsha.Identity.Shared;
using Ramsha.Translations.Shared;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.Tests;

public static class ModulePermissionTestPolicies
{
    public static IEnumerable<string> Names(Type type)
        => type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.Name != "GroupName")
            .Select(f => (string)f.GetRawConstantValue()!).Concat(type.GetNestedTypes().SelectMany(Names));

    public static void Identity(AuthorizationOptions options, bool allowAnonymous = false)
    {
        foreach (var name in Names(typeof(IdentityPermissions)))
            options.AddPolicy(name, p => { if (allowAnonymous) p.RequireAssertion(_ => true);
                else p.RequireAuthenticatedUser().RequireClaim("identity-admin", "true"); });
    }

    public static void Translations(AuthorizationOptions options)
    {
        foreach (var name in Names(typeof(TranslationsPermissions)))
            options.AddPolicy(name, p => p.RequireAuthenticatedUser().RequireClaim("translation-manager", "true"));
    }

    public static void Settings(AuthorizationOptions options)
    {
        foreach (var name in Names(typeof(SettingsManagementPermissions)))
            options.AddPolicy(name, p => p.RequireAuthenticatedUser().RequireClaim("settings-admin", "true"));
    }
}
