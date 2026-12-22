using Microsoft.Extensions.Options;
using Ramsha.Localization.Abstractions;
using Ramsha.Permissions.Shared;
using Ramsha.Settings;

namespace Ramsha.Permissions.Contracts;

/// <summary>Definitions only; no database access or runtime principal at catalog construction.</summary>
public sealed class PermissionsSettingDefinitionProvider(IOptions<PermissionPolicyOptions> options) : ISettingDefinitionProvider
{
    /// <inheritdoc />
    public void Define(ISettingDefinitionContext context)
    {
        context.Group(PermissionSettingNames.Group, group =>
        {
            group.DisplayName(LocalizableString.Create<RamshaPermissionsResource>("Policy:Title"));
            foreach (var (name, value) in PermissionSettingNames.Defaults(options.Value))
            {
                group.Setting<bool>(name, value)
                    .DisplayName(LocalizableString.Create<RamshaPermissionsResource>(name + ":DisplayName"))
                    .Description(LocalizableString.Create<RamshaPermissionsResource>(name + ":Description"))
                    .UserEditable(false).ExposeToClient(false)
                    // G = persisted system policy, M = declared defaults. Never user/company settings.
                    .Providers(["G", "M"]);
            }
        });
    }
}
