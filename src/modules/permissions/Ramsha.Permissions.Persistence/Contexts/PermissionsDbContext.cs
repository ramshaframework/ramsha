using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Permissions.Domain;

namespace Ramsha.Permissions.Persistence;

/// <summary>
/// Default EF Core database context persisting permission grants and audit logs.
/// </summary>
[ConnectionString(PermissionsDbContextConstants.ConnectionStringName)]
public sealed class PermissionsDbContext(DbContextOptions<PermissionsDbContext> options)
    : RamshaEFDbContext<PermissionsDbContext>(options), IPermissionsDbContext
{
    /// <inheritdoc />
    public DbSet<Permission> Permissions => Set<Permission>();

    /// <inheritdoc />
    public DbSet<PermissionAuditLog> PermissionAuditLogs => Set<PermissionAuditLog>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ConfigurePermissions();
    }
}
