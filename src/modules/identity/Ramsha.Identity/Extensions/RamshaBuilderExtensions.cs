
using Ramsha.Identity;
using Ramsha.Identity.Application;


namespace Ramsha;

public static class RamshaBuilderExtensions
{
    public static RamshaBuilder AddIdentity(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<IdentityModule>();
        return ramsha;
    }

    /// <summary>Configures service replacements before Identity's application
    /// services and generic controllers are built.</summary>
    public static RamshaBuilder AddIdentity(this RamshaBuilder ramsha,
        Action<RamshaIdentityServiceOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ramsha.AddIdentity();
        return ramsha.PrepareOptions(configure);
    }

}
