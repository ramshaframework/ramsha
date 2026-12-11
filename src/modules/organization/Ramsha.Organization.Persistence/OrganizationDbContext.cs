using Microsoft.EntityFrameworkCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.Domain;
namespace Ramsha.Organization.Persistence;

[ConnectionString("Organization")]
public interface IOrganizationDbContext : IRamshaEFDbContext
{
    DbSet<Company> Companies { get; }
    DbSet<Branch> Branches { get; }
    DbSet<CompanyGroup> CompanyGroups { get; }
    DbSet<GlobalOrganizationAccess> GlobalOrganizationAccesses { get; }
    DbSet<UserCompanyAccess> UserCompanyAccesses { get; }
    DbSet<UserBranchAccess> UserBranchAccesses { get; }
    DbSet<RoleCompanyAssignment> RoleCompanyAssignments { get; }
    DbSet<RoleBranchAssignment> RoleBranchAssignments { get; }
}
[ConnectionString("Organization")]
public class OrganizationDbContext(DbContextOptions<OrganizationDbContext> options)
    : RamshaEFDbContext<OrganizationDbContext>(options), IOrganizationDbContext
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<CompanyGroup> CompanyGroups => Set<CompanyGroup>();
    public DbSet<GlobalOrganizationAccess> GlobalOrganizationAccesses => Set<GlobalOrganizationAccess>();
    public DbSet<UserCompanyAccess> UserCompanyAccesses => Set<UserCompanyAccess>();
    public DbSet<UserBranchAccess> UserBranchAccesses => Set<UserBranchAccess>();
    public DbSet<RoleCompanyAssignment> RoleCompanyAssignments => Set<RoleCompanyAssignment>();
    public DbSet<RoleBranchAssignment> RoleBranchAssignments => Set<RoleBranchAssignment>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.ConfigureOrganization();
        base.OnModelCreating(builder);
    }
}
public static class OrganizationModelBuilderExtensions
{
    /// <summary>Applications can override table/schema mapping after this call.
    /// No default schema or automatic migrations are imposed.</summary>
    public static ModelBuilder ConfigureOrganization(this ModelBuilder builder)
    {
        builder.Entity<Company>(e =>
        {
            e.ToTable("Companies"); e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(50).IsRequired(); e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.DisplayName).HasMaxLength(250).IsRequired();
            e.HasOne<CompanyGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CompanyGroup>(e =>
        {
            e.ToTable("CompanyGroups"); e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(50).IsRequired(); e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.DisplayName).HasMaxLength(250).IsRequired();
        });
        builder.Entity<Branch>(e =>
        {
            e.ToTable("Branches"); e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(50).IsRequired(); e.Property(x => x.DisplayName).HasMaxLength(250).IsRequired();
            e.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique(); e.HasAlternateKey(x => new { x.CompanyId, x.Id });
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<GlobalOrganizationAccess>(e => { e.ToTable("GlobalOrganizationAccesses"); e.HasKey(x => x.UserId); e.Property(x => x.UserId).ValueGeneratedNever(); });
        builder.Entity<UserCompanyAccess>(e =>
        {
            e.ToTable("UserCompanyAccesses"); e.HasKey(x => new { x.UserId, x.CompanyId });
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserBranchAccess>(e =>
        {
            e.ToTable("UserBranchAccesses"); e.HasKey(x => new { x.UserId, x.CompanyId, x.BranchId });
            e.HasOne<UserCompanyAccess>().WithMany().HasForeignKey(x => new { x.UserId, x.CompanyId }).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.CompanyId, x.BranchId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<RoleCompanyAssignment>(e =>
        {
            e.ToTable("RoleCompanyAssignments"); e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.UserId, x.RoleId, x.CompanyId }).IsUnique();
            e.HasIndex(x => new { x.UserId, x.CompanyId });
            e.Property(x => x.ExpiresAtUtc).HasConversion(
                value => value.HasValue ? value.Value.UtcTicks : (long?)null,
                value => value.HasValue ? new DateTimeOffset(value.Value, TimeSpan.Zero) : (DateTimeOffset?)null);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<RoleBranchAssignment>(e =>
        {
            e.ToTable("RoleBranchAssignments"); e.HasKey(x => x.Id); e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => new { x.UserId, x.RoleId, x.CompanyId, x.BranchId }).IsUnique();
            e.HasIndex(x => new { x.UserId, x.CompanyId, x.BranchId });
            e.Property(x => x.ExpiresAtUtc).HasConversion(
                value => value.HasValue ? value.Value.UtcTicks : (long?)null,
                value => value.HasValue ? new DateTimeOffset(value.Value, TimeSpan.Zero) : (DateTimeOffset?)null);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.CompanyId, x.BranchId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        });
        return builder;
    }
}
