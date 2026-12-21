using Microsoft.Extensions.Caching.Hybrid;

namespace Ramsha.Caching;

/// <summary>
/// Provides a simplified abstraction over hybrid (in-memory and distributed) caching operations.
/// </summary>
public interface IRamshaCache
{
    /// <summary>
    /// Stores a value in the cache under the specified key.
    /// </summary>
    /// <typeparam name="T">The type of the cached value.</typeparam>
    /// <param name="key">The unique cache key.</param>
    /// <param name="value">The value to cache.</param>
    /// <param name="options">Optional expiration settings for this entry.</param>
    /// <param name="tags">Optional tags associated with this entry for grouped invalidation.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    ValueTask SetAsync<T>(
        string key,
        T value,
        RamshaCacheEntryOptions? options = null,
        IEnumerable<string>? tags = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the cached entry associated with the specified key.
    /// </summary>
    /// <param name="key">The unique cache key to remove.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    ValueTask RemoveAsync(
        string key,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes all cached entries associated with the specified tag.
    /// </summary>
    /// <param name="tag">The tag whose entries should be removed.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    ValueTask RemoveByTagAsync(
        string tag,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes all cached entries associated with any of the specified tags.
    /// </summary>
    /// <param name="tags">The tags whose entries should be removed.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    ValueTask RemoveByTagAsync(
        IEnumerable<string> tags,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a cached value by key, or invokes <paramref name="factory"/> to create and cache it if missing.
    /// </summary>
    /// <typeparam name="T">The type of the cached value.</typeparam>
    /// <param name="key">The unique cache key.</param>
    /// <param name="factory">The delegate invoked to produce the value on a cache miss.</param>
    /// <param name="options">Optional expiration settings for the newly cached entry.</param>
    /// <param name="tags">Optional tags associated with the entry for grouped invalidation.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The cached or newly created value.</returns>
    ValueTask<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, ValueTask<T>> factory,
        RamshaCacheEntryOptions? options = null,
        IEnumerable<string>? tags = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="IRamshaCache"/> implementation backed by <see cref="HybridCache"/>.
/// </summary>
/// <param name="cache">The underlying <see cref="HybridCache"/> instance.</param>
public class RamshaCache(HybridCache cache) : IRamshaCache
{
    /// <inheritdoc />
    public async ValueTask SetAsync<T>(
        string key,
        T value,
        RamshaCacheEntryOptions? options = null,
        IEnumerable<string>? tags = null,
        CancellationToken cancellationToken = default)
    {
        await cache.SetAsync(
            key,
            value,
            MapOptions(options),
            tags: tags,
            cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask RemoveAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        return cache.RemoveAsync(key, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, ValueTask<T>> factory,
        RamshaCacheEntryOptions? options = null,
        IEnumerable<string>? tags = null,
        CancellationToken cancellationToken = default)
    {
        return await cache.GetOrCreateAsync(
            key,
            factory,
            MapOptions(options),
            tags,
            cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask RemoveByTagAsync(
        string tag,
        CancellationToken cancellationToken = default)
    {
        return cache.RemoveByTagAsync(tag, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask RemoveByTagAsync(
        IEnumerable<string> tags,
        CancellationToken cancellationToken = default)
    {
        return cache.RemoveByTagAsync(tags, cancellationToken);
    }

    private static HybridCacheEntryOptions? MapOptions(RamshaCacheEntryOptions? options)
    {
        if (options is null)
        {
            return null;
        }

        return new HybridCacheEntryOptions
        {
            Expiration = options.Expiration,
            LocalCacheExpiration = options.LocalCacheExpiration
        };
    }
}
