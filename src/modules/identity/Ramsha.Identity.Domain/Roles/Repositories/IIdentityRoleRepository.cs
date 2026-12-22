using Ramsha.Common.Domain;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Repository contract for managing identity role aggregate roots.
/// </summary>
public interface IIdentityRoleRepository<TRole, TId> : IRepository<TRole, TId>
    where TId : IEquatable<TId>
    where TRole : RamshaIdentityRoleBase<TId>
{
}
