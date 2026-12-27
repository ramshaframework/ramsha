using Ramsha.Common.Domain;
using Ramsha.Identity.Contracts;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Repository contract for managing identity user aggregate roots and directory queries.
/// </summary>
public interface IIdentityUserRepository<TUser, TId> : IRepository<TUser, TId>
    where TId : IEquatable<TId>
    where TUser : RamshaIdentityUserBase<TId>
{
    /// <summary>Persists changes to a tracked or detached user aggregate. Existing custom repositories
    /// may rely on their unit of work; override to support detached updates explicitly.</summary>
    /// <remarks>Detached aggregates must include claims, roles, logins and tokens so omitted children can be reconciled safely.</remarks>
    Task UpdateAsync(TUser user, CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Authoritative user liveness + global role names. Custom stores must implement this
    /// capability before enabling dynamic roles; no empty/default fallback is permitted.</summary>
    Task<IdentityRoleMembershipSnapshot> GetRoleMembershipAsync(TId userId, DateTimeOffset utcNow, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("The Identity user repository does not support live role membership.");

    /// <summary>Executes a filtered, paged directory query across identity users.</summary>
    Task<PagedResultDto<TUser>> QueryDirectoryAsync(IdentityUserQuery query, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <summary>One batched join over global Identity UserRoles and Roles, never per-user manager calls.
    /// Existing custom repositories retain a compatible empty enrichment until they implement this capability.</summary>
    Task<IReadOnlyList<IdentityUserRoleName<TId>>> GetRoleNamesAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<IdentityUserRoleName<TId>>>([]);
}

/// <summary>Pairs a user identifier with an assigned global role name.</summary>
public sealed record IdentityUserRoleName<TId>(TId UserId, string RoleName);
