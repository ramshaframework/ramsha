namespace Ramsha.Caching;

/// <summary>
/// Configuration options for the Ramsha hybrid caching module.
/// </summary>
public class RamshaCachingOptions
{
    /// <summary>
    /// Gets or sets the maximum allowed payload size, in bytes, for a single cache entry.
    /// </summary>
    public int MaximumPayloadBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>
    /// Gets or sets the maximum allowed length, in characters, for a cache key.
    /// </summary>
    public int MaximumKeyLength { get; set; } = 1024;

    /// <summary>
    /// Gets or sets the default expiration options applied when entry-specific options are not provided.
    /// </summary>
    public RamshaCacheEntryOptions DefaultEntryOptions { get; set; } = new();
}
