using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Ramsha.Localization.Abstractions;
using Ramsha.Settings;

namespace Ramsha.Identity.Contracts;

[ResourceName("IdentitySettings")]
public sealed class IdentitySettingsResource;

/// <summary>Bootstrap options supply declaration defaults only. Runtime policy is
/// resolved afresh through settings; building this catalog never reads a DB.</summary>
public sealed class IdentitySettingDefinitionProvider(IOptions<IdentityOptions> bootstrap) : ISettingDefinitionProvider
{
    private static LocalizableString L(string key) => LocalizableString.Create<IdentitySettingsResource>(key);

    public void Define(ISettingDefinitionContext context)
    {
        var o = bootstrap.Value;
        context.Group("Identity", root =>
        {
            root.DisplayName(L("Identity"));
            root.Group("Identity:Password", group =>
            {
                group.DisplayName(L("Password"));
                group.Setting<int>(IdentitySettingNames.Password.RequiredLength, o.Password.RequiredLength)
                    .DisplayName(L("Password:RequiredLength"))
                    .Description(L("Password:RequiredLength:Description"));
                group.Setting<int>(IdentitySettingNames.Password.RequiredUniqueChars, o.Password.RequiredUniqueChars)
                    .DisplayName(L("Password:RequiredUniqueChars"))
                    .Description(L("Password:RequiredUniqueChars:Description"));
                group.Setting<bool>(IdentitySettingNames.Password.RequireDigit, o.Password.RequireDigit)
                    .DisplayName(L("Password:RequireDigit"));
                group.Setting<bool>(IdentitySettingNames.Password.RequireLowercase, o.Password.RequireLowercase)
                    .DisplayName(L("Password:RequireLowercase"));
                group.Setting<bool>(IdentitySettingNames.Password.RequireUppercase, o.Password.RequireUppercase)
                    .DisplayName(L("Password:RequireUppercase"));
                group.Setting<bool>(IdentitySettingNames.Password.RequireNonAlphanumeric, o.Password.RequireNonAlphanumeric)
                    .DisplayName(L("Password:RequireNonAlphanumeric"));
                group.Providers(["G", "C", "M"]);
            });
            root.Group("Identity:Lockout", group =>
            {
                group.DisplayName(L("Lockout"));
                group.Setting<bool>(IdentitySettingNames.Lockout.AllowedForNewUsers, o.Lockout.AllowedForNewUsers)
                    .DisplayName(L("Lockout:AllowedForNewUsers"))
                    .Description(L("Lockout:AllowedForNewUsers:Description"));
                group.Setting<int>(IdentitySettingNames.Lockout.MaxFailedAccessAttempts, o.Lockout.MaxFailedAccessAttempts)
                    .DisplayName(L("Lockout:MaxFailedAccessAttempts"))
                    .Description(L("Lockout:MaxFailedAccessAttempts:Description"));
                group.Setting<double>(IdentitySettingNames.Lockout.DefaultLockoutMinutes, o.Lockout.DefaultLockoutTimeSpan.TotalMinutes)
                    .DisplayName(L("Lockout:DefaultLockoutMinutes"))
                    .Description(L("Lockout:DefaultLockoutMinutes:Description"));
                group.Providers(["G", "C", "M"]);
            });
            root.Group("Identity:SignIn", group =>
            {
                group.DisplayName(L("SignIn"));
                group.Setting<bool>(IdentitySettingNames.SignIn.RequireConfirmedEmail, o.SignIn.RequireConfirmedEmail)
                    .DisplayName(L("SignIn:RequireConfirmedEmail"));
                group.Setting<bool>(IdentitySettingNames.SignIn.RequireConfirmedPhoneNumber, o.SignIn.RequireConfirmedPhoneNumber)
                    .DisplayName(L("SignIn:RequireConfirmedPhoneNumber"));
                group.Setting<bool>(IdentitySettingNames.SignIn.RequireConfirmedAccount, o.SignIn.RequireConfirmedAccount)
                    .DisplayName(L("SignIn:RequireConfirmedAccount"));
                group.Providers(["G", "C", "M"]);
            });
            root.Group("Identity:User", group =>
            {
                group.DisplayName(L("User"));
                group.Setting<bool>(IdentitySettingNames.User.RequireUniqueEmail, o.User.RequireUniqueEmail)
                    .DisplayName(L("User:RequireUniqueEmail"));
                group.Setting<string?>(IdentitySettingNames.User.AllowedUserNameCharacters, o.User.AllowedUserNameCharacters)
                    .DisplayName(L("User:AllowedUserNameCharacters"))
                    .Description(L("User:AllowedUserNameCharacters:Description"));
                group.Providers(["G", "C", "M"]);
            });
        });
    }
}
