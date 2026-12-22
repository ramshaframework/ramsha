using Ramsha.Organization.Identity;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling Organization-Identity integration.
/// </summary>
public static class RamshaOrganizationIdentityBuilderExtensions
{
    /// <summary>Registers <see cref="OrganizationIdentityModule"/>.</summary>
    public static RamshaBuilder AddOrganizationIdentity(this RamshaBuilder builder) => builder.AddModule<OrganizationIdentityModule>();
}
