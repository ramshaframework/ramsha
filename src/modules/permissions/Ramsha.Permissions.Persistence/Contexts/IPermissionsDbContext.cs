using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Persistence;

/// <summary>
/// EF Core database context contract for permission grants and audit logs.
/// </summary>
[ConnectionString(PermissionsDbContextConstants.ConnectionStringName)]
public interface IPermissionsDbContext : IRamshaEFDbContext
{
    /// <summary>Gets the permission grants and denials set.</summary>
    DbSet<Permission> Permissions { get; }

    /// <summary>Gets the permission audit logs set.</summary>
    DbSet<PermissionAuditLog> PermissionAuditLogs { get; }
}
