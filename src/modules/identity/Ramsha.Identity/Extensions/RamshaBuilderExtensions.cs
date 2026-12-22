using Ramsha.Identity;
using Ramsha.Identity.Application;

namespace Ramsha;

/// <summary>
/// <see cref="RamshaBuilder"/> extensions for enabling the identity module.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>Registers <see cref="IdentityModule"/>.</summary>
    public static RamshaBuilder AddIdentity(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<IdentityModule>();
        return ramsha;
    }

    /// <summary>Configures service replacements before Identity's application
    /// services and generic controllers are built.</summary>
    public static RamshaBuilder AddIdentity(
        this RamshaBuilder ramsha,
        Action<RamshaIdentityServiceOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ramsha.AddIdentity();
        return ramsha.PrepareOptions(configure);
    }
}
