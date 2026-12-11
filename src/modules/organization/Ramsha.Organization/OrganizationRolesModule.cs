using Ramsha.Organization.Application;

namespace Ramsha.Organization;

/// <summary>Optional scoped role-access management using framework user/role finders.
/// No built-in Identity dependency. Does not change ordinary global UserRole membership.</summary>
public sealed class OrganizationRolesModule : RamshaModule
{
    public override void Register(RegisterContext context) => context.DependsOn<OrganizationModule>();
    public override void BuildServices(BuildServicesContext context)
        => context.Services.AddOrganizationRoleAssignmentServices();
}
