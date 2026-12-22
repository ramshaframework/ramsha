using Ramsha.Common.Domain;

namespace Ramsha.Permissions.Domain;

/// <summary>
/// Repository contract for managing <see cref="Permission"/> entities.
/// </summary>
public interface IPermissionRepository : IRepository<Permission, Guid>
{
}
