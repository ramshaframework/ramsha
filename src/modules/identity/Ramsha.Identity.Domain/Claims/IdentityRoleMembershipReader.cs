using System.Collections.Concurrent;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Scoped, thread-safe reader caching live global role membership snapshots per user ID.
/// </summary>
public sealed class IdentityRoleMembershipReader<TUser, TId>(IIdentityUserRepository<TUser, TId> users)
    : IIdentityRoleMembershipReader<TId>, IDisposable
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUserBase<TId>
{
    private readonly ConcurrentDictionary<object, Lazy<Task<IdentityRoleMembershipSnapshot>>> _snapshots = new();
    // Different principals may be authenticated in one request; serialize use of a shared DbContext.
    private readonly SemaphoreSlim _database = new(1, 1);

    /// <inheritdoc />
    public Task<IdentityRoleMembershipSnapshot> ReadAsync(TId userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userId);
        cancellationToken.ThrowIfCancellationRequested();
        return _snapshots.GetOrAdd(
            userId,
            _ => new(() => ReadCoreAsync(userId, cancellationToken), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    private async Task<IdentityRoleMembershipSnapshot> ReadCoreAsync(TId id, CancellationToken ct)
    {
        await _database.WaitAsync(ct);
        try
        {
            var snapshot = await users.GetRoleMembershipAsync(id, DateTimeOffset.UtcNow, ct);
            var roles = snapshot.Exists && !snapshot.IsLockedOut
                ? snapshot.Roles.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray()
                : [];
            return snapshot with { Roles = Array.AsReadOnly(roles) };
        }
        finally
        {
            _database.Release();
        }
    }

    /// <inheritdoc />
    public void Dispose() => _database.Dispose();
}
