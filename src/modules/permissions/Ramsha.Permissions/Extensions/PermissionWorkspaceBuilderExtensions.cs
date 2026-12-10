using Ramsha.Permissions;
namespace Ramsha;
public static class PermissionWorkspaceBuilderExtensions
{
    public static RamshaBuilder AddPermissionsWorkspace(this RamshaBuilder builder) => builder.AddModule<PermissionsWorkspaceModule>();
}
