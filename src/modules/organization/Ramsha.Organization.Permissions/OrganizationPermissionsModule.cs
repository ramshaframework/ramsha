using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Shared;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Organization.Permissions;

/// <summary>
/// Integration module wiring scoped company/branch permission resolvers, policies, and cache invalidators.
/// </summary>
public sealed class OrganizationPermissionsModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<PermissionsContractsModule>().DependsOn<OrganizationContractsModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        // Replace only the default endpoint gates for role assignments. Target-aware
        // service authorization remains mandatory, and explicit host policies win.
        context.Services.AddAuthorizationCore(options =>
        {
            foreach (var name in new[] { OrganizationPermissions.RoleAssignments.Default, OrganizationPermissions.RoleAssignments.Manage })
            {
                if (options.GetPolicy(name) is null)
                {
                    options.AddPolicy(name, policy => policy.RequireAuthenticatedUser());
                }
            }
        });
        context.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IAuthorizationHandler, RoleAssignmentPermissionHandler>());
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
        context.Services.Configure<PermissionManagementOptions>(options =>
        {
            options.OrganizationRoleAssignmentPermissionName = OrganizationPermissions.RoleAssignments.Manage;
            foreach (var permission in new[]
            {
                OrganizationPermissions.Companies.Create,
                OrganizationPermissions.Companies.SetActive,
                OrganizationPermissions.Companies.AssignGroup,
                OrganizationPermissions.Access.ManageGlobal,
                OrganizationPermissions.CompanyGroups.Default,
                OrganizationPermissions.CompanyGroups.Create,
                OrganizationPermissions.CompanyGroups.Update,
                OrganizationPermissions.CompanyGroups.SetActive,
                OrganizationPermissions.CompanyGroups.Delete
            })
            {
                options.GlobalOnlyPermissions.Add(permission);
            }
        });
        context.Services.AddScoped<IOrganizationRoleAssignmentPolicy, PermissionRoleAssignmentPolicy>();
        context.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IOrganizationChangeHandler, OrganizationPermissionCacheInvalidator>());
    }
}

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling Organization-Permissions integration.
/// </summary>
public static class OrganizationPermissionsBuilderExtensions
{
    /// <summary>Registers <see cref="OrganizationPermissionsModule"/>.</summary>
    public static RamshaBuilder AddOrganizationPermissions(this RamshaBuilder builder) => builder.AddModule<OrganizationPermissionsModule>();
}
