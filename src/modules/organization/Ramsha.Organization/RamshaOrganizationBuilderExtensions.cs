using Ramsha.Organization;
namespace Ramsha;
public static class RamshaOrganizationBuilderExtensions
{
    public static RamshaBuilder AddOrganizationRoles(this RamshaBuilder builder) => builder.AddModule<OrganizationRolesModule>();
    public static RamshaBuilder AddOrganization(this RamshaBuilder builder) => builder.AddModule<OrganizationModule>();
}
