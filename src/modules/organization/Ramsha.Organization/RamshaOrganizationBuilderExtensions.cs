using Ramsha.Organization;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling the organization module.
/// </summary>
public static class RamshaOrganizationBuilderExtensions
{
    /// <summary>Registers <see cref="OrganizationModule"/>.</summary>
    public static RamshaBuilder AddOrganization(this RamshaBuilder builder) => builder.AddModule<OrganizationModule>();
}
