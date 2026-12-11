using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.SettingsManagement.Contracts;

public sealed class SettingsManagementPermissionDefinitionProvider : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaSettingsManagementUiResource>(key);
        context.Group(SettingsManagementPermissions.GroupName, group =>
        {
            group.DisplayName(L("settingsManagement.permissions"));
            group.Permission(SettingsManagementPermissions.Default).DisplayName(L(SettingsManagementPermissions.Default)).Children(children =>
            {
                children.Permission(SettingsManagementPermissions.Update).DisplayName(L(SettingsManagementPermissions.Update));
                children.Permission(SettingsManagementPermissions.Reset).DisplayName(L(SettingsManagementPermissions.Reset));
            });
        });
    }
}
