using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Identity;
using Ramsha.Identity.Domain;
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
        var entities = types.GetRamshaIdentityEntitiesTypes();
        context.Services.Replace(ServiceDescriptor.Scoped<IPermissionIdentityDirectory, IdentityPermissionDirectory>());
        context.Services.Replace(ServiceDescriptor.Scoped<IPermissionRoleAssignments, IdentityPermissionRoleAssignments>());
        var hooked = typeof(PermissionAwareRoleManager<,,>).MakeGenericType(entities.RoleType, entities.UserRoleType, entities.RoleClaimType);
        var original = typeof(RamshaIdentityRoleManager<,,,>).MakeGenericType(entities.RoleType, typeof(Guid), entities.UserRoleType, entities.RoleClaimType);
        context.Services.AddScoped(hooked);
        context.Services.Replace(ServiceDescriptor.Scoped(original, sp => sp.GetRequiredService(hooked)));
        // AddIdentityCore may already have installed the plain RoleManager, which
        // Identity's TryAdd registration preserves. Replace that default only;
        // explicitly supplied application managers remain authoritative.
        var roleManager = typeof(RoleManager<>).MakeGenericType(entities.RoleType);
        var existingManager = context.Services.LastOrDefault(d => d.ServiceType == roleManager);
        if (existingManager is null || existingManager.ImplementationType == roleManager)
            context.Services.Replace(ServiceDescriptor.Scoped(roleManager, sp => sp.GetRequiredService(hooked)));
    }
}

public static class IdentityPermissionsBuilderExtensions
{
    public static RamshaBuilder AddIdentityPermissions(this RamshaBuilder builder) => builder.AddModule<IdentityPermissionsModule>();
}
