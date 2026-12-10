using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Ramsha.Identity.Domain;


public class RamshaIdentityRoleManager<TRole>(
        IRoleStore<TRole> store,
        IEnumerable<IRoleValidator<TRole>> roleValidators,
        ILookupNormalizer keyNormalizer,
        IdentityErrorDescriber errors,
        ILogger<RamshaIdentityRoleManager<TRole>> logger
) : RamshaIdentityRoleManager<TRole, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>>(
              store,
              roleValidators,
              keyNormalizer,
              errors,
              logger
)
where TRole : RamshaIdentityRole, new()
{

}


public class RamshaIdentityRoleManager<TRole, TId, TUserRole, TRoleClaim> : RoleManager<TRole>
where TRole : RamshaIdentityRole<TId, TUserRole, TRoleClaim>, new()
   where TId : IEquatable<TId>
    where TUserRole : RamshaIdentityUserRole<TId>, new()
    where TRoleClaim : RamshaIdentityRoleClaim<TId>, new()
{

    public RamshaIdentityRoleManager(
        IRoleStore<TRole> store,
        IEnumerable<IRoleValidator<TRole>> roleValidators,
        ILookupNormalizer keyNormalizer,
        IdentityErrorDescriber errors,
        ILogger<RamshaIdentityRoleManager<TRole, TId, TUserRole, TRoleClaim>> logger)
        : base(
              store,
              roleValidators,
              keyNormalizer,
              errors,
              logger)
    {

    }

}
