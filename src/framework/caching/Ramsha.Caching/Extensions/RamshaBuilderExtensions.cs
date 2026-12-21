using Ramsha.Caching;

namespace Ramsha;

/// <summary>
/// Extension methods for registering Ramsha caching on <see cref="RamshaBuilder"/>.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>
    /// Adds the <see cref="CachingModule"/> to the Ramsha application builder.
    /// </summary>
    /// <param name="builder">The Ramsha application builder.</param>
    /// <returns>The same <see cref="RamshaBuilder"/> instance for chaining.</returns>
    public static RamshaBuilder AddCaching(this RamshaBuilder builder)
    {
        return builder.AddModule<CachingModule>();
    }
}
