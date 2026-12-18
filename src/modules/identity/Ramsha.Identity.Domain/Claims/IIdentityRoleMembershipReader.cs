namespace Ramsha.Identity.Domain;

/// <summary>Trusted live global Identity membership, independent of HTTP and token claims.
/// A scoped reader pins one snapshot per user; use a fresh scope to observe committed changes.</summary>
public interface IIdentityRoleMembershipReader<TId> where TId : IEquatable<TId>
{
    Task<IdentityRoleMembershipSnapshot> ReadAsync(TId userId, CancellationToken cancellationToken = default);
}

public sealed record IdentityRoleMembershipSnapshot(bool Exists, bool IsLockedOut, IReadOnlyList<string> Roles);
