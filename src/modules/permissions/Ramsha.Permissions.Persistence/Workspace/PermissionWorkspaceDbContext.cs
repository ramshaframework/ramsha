using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Permissions.Domain;
namespace Ramsha.Permissions.Persistence;
[ConnectionString("Permissions")]
public interface IPermissionWorkspaceDbContext : IPermissionsDbContext
{
    DbSet<PermissionAuditLog> PermissionAuditLogs { get; }
}
[ConnectionString("Permissions")]
public sealed class PermissionWorkspaceDbContext(DbContextOptions<PermissionWorkspaceDbContext> options)
    : RamshaEFDbContext<PermissionWorkspaceDbContext>(options), IPermissionWorkspaceDbContext
{
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<PermissionAuditLog> PermissionAuditLogs => Set<PermissionAuditLog>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ConfigurePermissions().ConfigurePermissionWorkspace();
        base.OnModelCreating(builder);
    }
}
public static class PermissionWorkspaceModelBuilderExtensions
{
    public static ModelBuilder ConfigurePermissionWorkspace(this ModelBuilder builder)
    {
        builder.Entity<PermissionAuditLog>(e =>
        {
            e.ToTable("PermissionAuditLogs"); e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Operation).HasMaxLength(150).IsRequired();
            e.Property(x => x.ActorUserName).HasMaxLength(256); e.Property(x => x.ProviderName).HasMaxLength(20);
            e.Property(x => x.ProviderKey).HasMaxLength(1000); e.Property(x => x.TargetRoleName).HasMaxLength(256);
            e.Property(x => x.ErrorCode).HasMaxLength(150); e.Property(x => x.ErrorMessage).HasMaxLength(2000);
            e.HasIndex(x => x.TimestampUtc); e.HasIndex(x => new { x.CompanyId, x.BranchId, x.TimestampUtc });
        });
        return builder;
    }
}
public sealed class EFCorePermissionAuditRepository : EFCoreRepository<IPermissionWorkspaceDbContext, PermissionAuditLog, Guid>, IPermissionAuditRepository
{
    public async Task<IReadOnlyList<PermissionAuditLog>> GetRecentAsync(Expression<Func<PermissionAuditLog, bool>> predicate,
        int skip, int take, CancellationToken cancellationToken = default)
        => await (await GetQueryAsync()).AsNoTracking().Where(predicate).OrderByDescending(x => x.TimestampUtc).ThenByDescending(x => x.Id)
            .Skip(skip).Take(take).ToListAsync(cancellationToken);
}
