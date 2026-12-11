using Ramsha.Permissions.Application;

namespace Ramsha.Permissions;

/// <summary>Enables workspace services. Persistence is owned by the single Permissions context.</summary>
public sealed class PermissionsWorkspaceModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<PermissionsModule>();
    public override void BuildServices(BuildServicesContext context)
        => context.Services.AddPermissionWorkspaceServices();
}
