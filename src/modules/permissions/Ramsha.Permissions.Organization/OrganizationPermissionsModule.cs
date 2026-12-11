using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Identity;
using Ramsha.Organization.Identity;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
namespace Ramsha.Permissions.Organization;
public sealed class OrganizationPermissionsModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<PermissionsWorkspaceModule>().DependsOn<IdentityModule>().DependsOn<OrganizationIdentityModule>();
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.Replace(ServiceDescriptor.Scoped<IPermissionRoleAssignments, OrganizationPermissionRoleAssignments>());
        context.Services.AddScoped<RoleCompanyPermissionValueResolver>();
        context.Services.AddScoped<RoleCompanyBranchPermissionValueResolver>();
        context.Services.AddScoped<UserCompanyPermissionValueResolver>();
        context.Services.AddScoped<UserCompanyBranchPermissionValueResolver>();
        context.Services.Configure<RamshaPermissionOptions>(o =>
        {
            o.ValueResolvers.TryAdd<RoleCompanyPermissionValueResolver>();
            o.ValueResolvers.TryAdd<RoleCompanyBranchPermissionValueResolver>();
            o.ValueResolvers.TryAdd<UserCompanyPermissionValueResolver>();
            o.ValueResolvers.TryAdd<UserCompanyBranchPermissionValueResolver>();
        });
        context.Services.Replace(ServiceDescriptor.Transient<IOrganizationManagementAuthorizer, PermissionOrganizationManagementAuthorizer>());
        context.Services.AddScoped<IOrganizationRoleAssignmentPolicy, PermissionRoleAssignmentPolicy>();

    }
}
public static class OrganizationPermissionsBuilderExtensions
{
    public static RamshaBuilder AddOrganizationPermissions(this RamshaBuilder builder) => builder.AddModule<OrganizationPermissionsModule>();
}
