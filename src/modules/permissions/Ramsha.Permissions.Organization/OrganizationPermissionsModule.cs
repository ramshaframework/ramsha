using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Shared;
using Ramsha.Organization.Identity;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
namespace Ramsha.Permissions.Organization;
public sealed class OrganizationPermissionsModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<PermissionsWorkspaceModule>().DependsOn<OrganizationIdentityModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        var types = context.Services.ExecutePreparedOptions<RamshaTypeReplacementOptions>();
        if (types.GetIdentityIdOrBase() != typeof(Guid)) throw new RamshaException("Organization permissions require Guid Identity keys.");
        var entities = types.GetRamshaIdentityEntitiesTypes();
        var directory = typeof(IdentityPermissionDirectory<,>).MakeGenericType(entities.UserType, entities.RoleType);
        context.Services.AddScoped(directory);
        context.Services.Replace(ServiceDescriptor.Scoped(typeof(IPermissionIdentityDirectory), sp => sp.GetRequiredService(directory)));
        context.Services.Replace(ServiceDescriptor.Scoped<IPermissionRoleAssignments, OrganizationPermissionRoleAssignments>());
        context.Services.AddScoped<UserCompanyPermissionValueResolver>();
        context.Services.AddScoped<UserCompanyBranchPermissionValueResolver>();
        context.Services.Configure<RamshaPermissionOptions>(o =>
        {
            o.ValueResolvers.TryAdd<UserCompanyPermissionValueResolver>();
            o.ValueResolvers.TryAdd<UserCompanyBranchPermissionValueResolver>();
        });
        context.Services.Replace(ServiceDescriptor.Transient<IOrganizationManagementAuthorizer, PermissionOrganizationManagementAuthorizer>());
        context.Services.AddScoped<IOrganizationRoleAssignmentPolicy, PermissionRoleAssignmentPolicy>();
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
public static class OrganizationPermissionsBuilderExtensions
{
    public static RamshaBuilder AddOrganizationPermissions(this RamshaBuilder builder) => builder.AddModule<OrganizationPermissionsModule>();
}
