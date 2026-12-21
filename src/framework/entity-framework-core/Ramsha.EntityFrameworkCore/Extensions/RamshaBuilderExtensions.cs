using Ramsha.EntityFrameworkCore;

namespace Ramsha;

/// <summary>
/// Extension methods for registering <see cref="EntityFrameworkCoreModule"/> on <see cref="RamshaBuilder"/>.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>
    /// Adds Entity Framework Core support to the Ramsha application builder.
    /// </summary>
    /// <param name="ramsha">The Ramsha builder instance.</param>
    /// <returns>The same <see cref="RamshaBuilder"/> instance for chaining.</returns>
    public static RamshaBuilder AddEntityFrameworkCore(this RamshaBuilder ramsha)
    {
        ramsha.AddModule<EntityFrameworkCoreModule>();
        return ramsha;
    }
}
