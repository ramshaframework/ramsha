using Ramsha.Permissions.Shared;
using Microsoft.Extensions.Options;
using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Permissions.Contracts;
namespace Ramsha.Permissions.Application;
public sealed class PermissionWorkspaceDefinitionProvider(IOptions<PermissionManagementOptions> options) : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<RamshaPermissionsUiResource>(key);
        context.Group("permissionWorkspace", group =>
        {
            group.DisplayName(L("Permissions"));
            group.Permission(options.Value.PermissionName).DisplayName(L("Permissions")).Children(children =>
            {
                children.Permission(options.Value.ManagePermissionName).DisplayName(L("ManagePermissions"));
                children.Permission(options.Value.ManageGlobalPermissionName).DisplayName(L("ManageGlobalPermissions")).WithProviders(["U"]);
                children.Permission(options.Value.ManageRoleAssignmentsPermissionName).DisplayName(L("ManageRoleAssignments"));
            });
        });
    }
}
