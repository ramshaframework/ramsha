using Ramsha.Permissions;
using Ramsha.Permissions.Application;
namespace Ramsha;
public static class PermissionWorkspaceBuilderExtensions
{
    public static RamshaBuilder AddPermissionsWorkspace(this RamshaBuilder builder) => builder.AddModule<PermissionsModule>().AddModule<PermissionsWorkspaceModule>();
}
