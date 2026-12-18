using Ramsha.Organization.Identity;
namespace Ramsha;
public static class RamshaOrganizationIdentityBuilderExtensions
{
    public static RamshaBuilder AddOrganizationIdentity(this RamshaBuilder builder) => builder.AddModule<OrganizationIdentityModule>();
}
