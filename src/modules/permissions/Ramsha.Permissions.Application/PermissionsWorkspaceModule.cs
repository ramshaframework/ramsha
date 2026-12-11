namespace Ramsha.Permissions.Application;

/// <summary>Enables application-layer workspace services only. The host supplies persistence and optional APIs.</summary>
public sealed class PermissionsWorkspaceModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<PermissionsApplicationModule>();
    public override void BuildServices(BuildServicesContext context)
        => context.Services.AddPermissionWorkspaceServices();
}
