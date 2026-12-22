using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha.Common.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;

namespace Ramsha.Organization.Application;

/// <summary>
/// Application module registering organization query, membership, access, and role assignment services.
/// </summary>
public class OrganizationApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<OrganizationDomainModule>().DependsOn<CommonApplicationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.TryAddTransient<IOrganizationManagementAuthorizer, OrganizationManagementAuthorizer>();
        context.Services.TryAddTransient<OrganizationAccessQueryService>();
        context.Services.TryAddTransient<OrganizationRoleAssignmentQueryService>();
        context.Services.TryAddTransient<OrganizationAssignmentEnricher>();
        context.Services.TryAddTransient<IOrganizationService, OrganizationService>();
        context.Services.TryAddTransient<IOrganizationAccessService, OrganizationAccessService>();
        context.Services.TryAddTransient<IOrganizationRoleAssignmentService, OrganizationRoleAssignmentService>();
        context.Services.TryAddTransient<ICompanyMembershipQueryService, CompanyMembershipQueryService>();
        context.Services.TryAddTransient<ICompanyMembershipService, CompanyMembershipService>();
        context.Services.TryAddTransient<ICompanyRoleQueryService, CompanyRoleQueryService>();
    }
}
