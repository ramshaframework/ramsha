using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

/// <summary>
/// Declares base permissions for viewing, updating, and resetting managed settings.
/// </summary>
public sealed class SettingsManagementPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    /// <inheritdoc />
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaSettingsManagementUiResource>(key);
        context.Group(SettingsManagementPermissions.GroupName, group =>
        {
            group.DisplayName(L("settingsManagement.permissions"));
            group.Permission(SettingsManagementPermissions.Default).DisplayName(L(SettingsManagementPermissions.Default)).WithProviders(["U", "R"]).Children(children =>
            {
                children.Permission(SettingsManagementPermissions.Update).DisplayName(L(SettingsManagementPermissions.Update)).WithProviders(["U", "R"]);
                children.Permission(SettingsManagementPermissions.Reset).DisplayName(L(SettingsManagementPermissions.Reset)).WithProviders(["U", "R"]);
            });
        });
    }
}
