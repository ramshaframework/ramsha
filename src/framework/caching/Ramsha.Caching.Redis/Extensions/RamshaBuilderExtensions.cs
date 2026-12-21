using Ramsha.Caching.Redis;

namespace Ramsha;

/// <summary>
/// Extension methods for registering Ramsha Redis caching on <see cref="RamshaBuilder"/>.
/// </summary>
public static class RamshaBuilderExtensions
{
    /// <summary>
    /// Adds the <see cref="RedisCachingModule"/> to the Ramsha application builder.
    /// </summary>
    /// <param name="builder">The Ramsha application builder.</param>
    /// <returns>The same <see cref="RamshaBuilder"/> instance for chaining.</returns>
    public static RamshaBuilder AddRedisCaching(this RamshaBuilder builder)
    {
        return builder.AddModule<RedisCachingModule>();
    }
}
