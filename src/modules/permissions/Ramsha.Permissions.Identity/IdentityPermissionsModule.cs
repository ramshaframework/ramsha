using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Identity;
using Ramsha.Identity.Shared;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Identity;

/// <summary>Identity-only workspace integration. No Organization reference, tables or scope requirement.</summary>
public sealed class IdentityPermissionsModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<PermissionsWorkspaceModule>().DependsOn<IdentityModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        var types = context.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        if (types.GetIdentityIdOrBase() != typeof(Guid)) throw new RamshaException("Identity permissions currently require Guid Identity keys.");
        context.Services.Replace(ServiceDescriptor.Scoped<IPermissionRoleAssignments, IdentityPermissionRoleAssignments>());
    }
}

public static class IdentityPermissionsBuilderExtensions
{
    public static RamshaBuilder AddIdentityPermissions(this RamshaBuilder builder) => builder.AddModule<IdentityPermissionsModule>();
}
