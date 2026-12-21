namespace Ramsha.Caching;

/// <summary>
/// Expiration settings for a cache entry stored via <see cref="IRamshaCache"/>.
/// </summary>
public class RamshaCacheEntryOptions
{
    /// <summary>
    /// Gets or sets the expiration duration for the entry in the distributed (L2) cache.
    /// </summary>
    public TimeSpan Expiration { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Gets or sets the expiration duration for the entry in the local in-memory (L1) cache.
    /// </summary>
    public TimeSpan LocalCacheExpiration { get; set; } = TimeSpan.FromSeconds(5);
}
