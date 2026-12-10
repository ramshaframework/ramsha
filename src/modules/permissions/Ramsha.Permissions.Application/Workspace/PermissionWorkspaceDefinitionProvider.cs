using Ramsha.Authorization;
using Ramsha.Permissions.Contracts;
namespace Ramsha.Permissions.Application;
public sealed class PermissionWorkspaceDefinitionProvider : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
    {
        context.Group("permissionWorkspace", group =>
        {
            group.Permission(PermissionWorkspacePermissions.Permissions.Default).Children(children =>
            {
                children.Permission(PermissionWorkspacePermissions.Permissions.Manage);
                children.Permission(PermissionWorkspacePermissions.Permissions.ManageGlobal).WithProviders(["U"]);
                children.Permission(PermissionWorkspacePermissions.Permissions.ManageRoleAssignments);
            });
        });
    }
}
