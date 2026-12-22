namespace Ramsha.Identity.Domain;

/// <summary>Trusted live global Identity membership, independent of HTTP and token claims.
/// A scoped reader pins one snapshot per user; use a fresh scope to observe committed changes.</summary>
public interface IIdentityRoleMembershipReader<TId> where TId : IEquatable<TId>
{
    /// <summary>Reads the user's current existence, lockout status, and global role names.</summary>
    Task<IdentityRoleMembershipSnapshot> ReadAsync(TId userId, CancellationToken cancellationToken = default);
}

/// <summary>Snapshot of a user's existence, lockout state, and global role names.</summary>
public sealed record IdentityRoleMembershipSnapshot(bool Exists, bool IsLockedOut, IReadOnlyList<string> Roles);
