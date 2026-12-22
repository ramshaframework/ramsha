using System.Globalization;
using Ramsha.Caching;
using Ramsha.Common.Domain;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Application;

/// <summary>
/// Tracks monotonic post-commit revision markers for UI snapshot freshness.
/// This is NOT a permission grant cache and never authorizes a server request.
/// </summary>
public sealed class PermissionRevisionStore(IRamshaCache cache)
    : IPermissionRevisionInvalidator, IPermissionRevisionReader
{
    private const string GlobalKey = "ramsha:permissions:revision:global";
    private static readonly TimeSpan RevisionRetention = TimeSpan.FromHours(24);

    /// <inheritdoc />
    public Task BumpGlobalAsync(CancellationToken cancellationToken = default)
        => WriteTokenAsync(GlobalKey, cancellationToken);

    /// <inheritdoc />
    public Task BumpUserAsync(Guid userId, CancellationToken cancellationToken = default)
        => userId == Guid.Empty
            ? Task.CompletedTask
            : WriteTokenAsync(UserKey(userId), cancellationToken);

    /// <inheritdoc />
    public Task BumpCompanyAsync(Guid companyId, CancellationToken cancellationToken = default)
        => companyId == Guid.Empty
            ? Task.CompletedTask
            : WriteTokenAsync(CompanyKey(companyId), cancellationToken);

    /// <inheritdoc />
    public async Task<string> GetRevisionAsync(
        Guid userId,
        Guid? companyId,
        CancellationToken cancellationToken = default)
    {
        var globalToken = await ReadOrInitAsync(GlobalKey, cancellationToken);
        var userToken = await ReadOrInitAsync(UserKey(userId), cancellationToken);
        var companyToken = companyId.HasValue
            ? await ReadOrInitAsync(CompanyKey(companyId.Value), cancellationToken)
            : "0";
        return $"{globalToken}:{userToken}:{companyToken}";
    }

    private async Task<string> ReadOrInitAsync(string key, CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync(
            key,
            factory: _ => ValueTask.FromResult(NewToken()),
            options: new RamshaCacheEntryOptions
            {
                Expiration = RevisionRetention,
                LocalCacheExpiration = TimeSpan.FromSeconds(10)
            },
            cancellationToken: cancellationToken);
    }

    private async Task WriteTokenAsync(string key, CancellationToken cancellationToken)
    {
        await cache.RemoveAsync(key);
        await cache.GetOrCreateAsync(
            key,
            factory: _ => ValueTask.FromResult(NewToken()),
            options: new RamshaCacheEntryOptions
            {
                Expiration = RevisionRetention,
                LocalCacheExpiration = TimeSpan.FromSeconds(10)
            },
            cancellationToken: cancellationToken);
    }

    private static string NewToken()
        => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture)
           + "-" + Guid.NewGuid().ToString("N")[..8];

    private static string UserKey(Guid userId) => $"ramsha:permissions:revision:user:{userId:N}";
    private static string CompanyKey(Guid companyId) => $"ramsha:permissions:revision:company:{companyId:N}";
}
