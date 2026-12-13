using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ramsha.Common.Domain;
using Ramsha.Identity.Contracts;


namespace Ramsha.Identity.Domain;

public interface IIdentityUserRepository<TUser, TId> : IRepository<TUser, TId>
 where TId : IEquatable<TId>
 where TUser : RamshaIdentityUserBase<TId>
{
    Task<PagedResultDto<TUser>> QueryDirectoryAsync(IdentityUserQuery query, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    /// <summary>One batched join over global Identity UserRoles and Roles, never per-user manager calls.
    /// Existing custom repositories retain a compatible empty enrichment until they implement this capability.</summary>
    Task<IReadOnlyList<IdentityUserRoleName<TId>>> GetRoleNamesAsync(IReadOnlyCollection<TId> userIds, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<IdentityUserRoleName<TId>>>([]);
}

public sealed record IdentityUserRoleName<TId>(TId UserId, string RoleName);
