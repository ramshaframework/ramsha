using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Opt-in definition extension, registered only by Organization.Settings.
/// </summary>
public sealed class OrganizationSettingsPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    /// <inheritdoc />
    public void Define(IPermissionDefinitionContext context)
    {
        foreach (var name in new[] { SettingsManagementPermissions.Default, SettingsManagementPermissions.Update, SettingsManagementPermissions.Reset })
        {
            context.ConfigurePermission(name, permission => permission.WithProviders(["RC", "RCB", "UC", "UCB"]));
        }

        context.ConfigureGroup(SettingsManagementPermissions.GroupName, group =>
            group.Permission(SettingsManagementPermissions.ManageGlobal)
                .DisplayName(LocalizableString.Create<RamshaSettingsManagementUiResource>(SettingsManagementPermissions.ManageGlobal))
                .WithProviders(["U"]));
    }
}
