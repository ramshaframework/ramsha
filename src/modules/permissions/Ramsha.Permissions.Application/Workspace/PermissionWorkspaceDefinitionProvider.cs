using Ramsha.Authorization;
using Ramsha.Localization.Abstractions;
using Ramsha.Permissions.Contracts;
namespace Ramsha.Permissions.Application;
public sealed class PermissionWorkspaceDefinitionProvider : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        LocalizableString L(string key) => LocalizableString.Create<PermissionWorkspaceResource>(key);
        context.Group("permissionWorkspace", group =>
        {
            group.DisplayName(L("Permissions"));
            group.Permission(PermissionWorkspacePermissions.Permissions.Default).DisplayName(L("Permissions")).Children(children =>
            {
                children.Permission(PermissionWorkspacePermissions.Permissions.Manage).DisplayName(L("ManagePermissions"));
                children.Permission(PermissionWorkspacePermissions.Permissions.ManageGlobal).DisplayName(L("ManageGlobalPermissions")).WithProviders(["U"]);
                children.Permission(PermissionWorkspacePermissions.Permissions.ManageRoleAssignments).DisplayName(L("ManageRoleAssignments"));
            });
        });
    }
}
