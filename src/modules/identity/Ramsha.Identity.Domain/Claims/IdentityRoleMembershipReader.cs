using System.Collections.Concurrent;

namespace Ramsha.Identity.Domain;

public sealed class IdentityRoleMembershipReader<TUser, TId>(IIdentityUserRepository<TUser, TId> users)
    : IIdentityRoleMembershipReader<TId>, IDisposable
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUserBase<TId>
{
    private readonly ConcurrentDictionary<object, Lazy<Task<IdentityRoleMembershipSnapshot>>> snapshots = new();
    // Different principals may be authenticated in one request; serialize use of a shared DbContext.
    private readonly SemaphoreSlim database = new(1, 1);

    public Task<IdentityRoleMembershipSnapshot> ReadAsync(TId userId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(userId);
        cancellationToken.ThrowIfCancellationRequested();
        return snapshots.GetOrAdd(userId, _ => new(() => ReadCoreAsync(userId, cancellationToken),
            LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    private async Task<IdentityRoleMembershipSnapshot> ReadCoreAsync(TId id, CancellationToken ct)
    {
        await database.WaitAsync(ct);
        try
        {
            var snapshot = await users.GetRoleMembershipAsync(id, DateTimeOffset.UtcNow, ct);
            var roles = snapshot.Exists && !snapshot.IsLockedOut
                ? snapshot.Roles.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray()
                : [];
            return snapshot with { Roles = Array.AsReadOnly(roles) };
        }
        finally { database.Release(); }
    }

    public void Dispose() => database.Dispose();
}
