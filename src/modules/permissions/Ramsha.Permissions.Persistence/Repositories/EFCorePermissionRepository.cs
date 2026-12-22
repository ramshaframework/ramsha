using Ramsha.EntityFrameworkCore;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Persistence;

/// <summary>
/// EF Core implementation of <see cref="IPermissionRepository"/>.
/// </summary>
public class EFCorePermissionRepository
    : EFCoreRepository<IPermissionsDbContext, Permission, Guid>, IPermissionRepository
{
}
