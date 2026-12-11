using Ramsha.Organization.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Persistence;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Persistence;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Organization;
using Ramsha.Permissions.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class PermissionRoleLifecycleTests
{
    [Fact]
    public async Task Organization_cleans_role_links_without_loading_Permissions_Identity()
    {
        await using var database = new Database(permissions: false); database.Initialize(); var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role = new RamshaIdentityRole(Guid.NewGuid(), "PlainOrganization");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        var company = new Company("ORG", "Org");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IRepository<OrganizationRoleAssignment>>().AddAsync(new(Guid.NewGuid(), role.Id, company.Id));
        await database.Work.Current!.SaveChangesAsync();
        using (var parent = database.Work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true))
        {
            var tracked = await roles.FindByIdAsync(role.Id.ToString()); Assert.NotNull(tracked);
            Assert.True((await roles.DeleteAsync(tracked)).Succeeded); await parent.RollbackAsync();
        }
        Assert.NotNull(await services.GetRequiredService<Ramsha.Identity.Contracts.IIdentityDirectory<Guid>>().FindRoleByIdAsync(role.Id));
        Assert.Single(await services.GetRequiredService<IRepository<OrganizationRoleAssignment>>().ReadOnlyListAsync());
        var loaded = await roles.FindByIdAsync(role.Id.ToString()); Assert.NotNull(loaded);
        Assert.True((await roles.DeleteAsync(loaded)).Succeeded);
        Assert.Empty(await services.GetRequiredService<IRepository<OrganizationRoleAssignment>>().ReadOnlyListAsync());
    }

    [Fact]
    public async Task Default_identity_manager_renames_exact_R_keys_and_removes_grants_and_assignments_on_delete()
    {
        await using var database = new Database(); database.Initialize();
        var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>();
        var role = new RamshaIdentityRole(Guid.NewGuid(), "OldName");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        Assert.True((await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read", "R", "OldName")).Succeeded);
        var company = new Company("TEST", "Test");
        await services.GetRequiredService<IRepository<Company>>().AddAsync(company);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IRepository<OrganizationRoleAssignment>>().AddAsync(new(Guid.NewGuid(),role.Id,company.Id));
        await database.Work.Current!.SaveChangesAsync();
        var loaded = await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(loaded); loaded.Name="NewName";
        Assert.True((await roles.UpdateAsync(loaded)).Succeeded);
        var maintenance = services.GetRequiredService<IRolePermissionGrantMaintenance>();
        Assert.False(await maintenance.HasRoleNameGrantsAsync("OldName"));
        Assert.True(await maintenance.HasRoleNameGrantsAsync("NewName"));
        Assert.True((await roles.DeleteAsync(loaded)).Succeeded);
        Assert.False(await maintenance.HasRoleNameGrantsAsync("NewName"));
        Assert.Empty(await services.GetRequiredService<IRepository<OrganizationRoleAssignment>>().ReadOnlyListAsync());
        Assert.Null(await services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole,Guid>>().ReadOnlyAsync(x=>x.Id==role.Id));
    }

    [Fact]
    public async Task Role_creation_does_not_inherit_orphaned_exact_name_grants()
    {
        await using var database = new Database(); database.Initialize();
        var services=database.Services;
        Assert.True((await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read","R","Orphan")).Succeeded);
        var result=await services.GetRequiredService<RoleManager<RamshaIdentityRole>>().CreateAsync(new(Guid.NewGuid(),"Orphan"));
        Assert.False(result.Succeeded); Assert.Contains(result.Errors,e=>e.Code=="OrphanRoleGrants");
        Assert.Empty(await services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole,Guid>>().ReadOnlyListAsync());
    }

    [Fact]
    public async Task Rolled_back_role_rename_preserves_name_and_grants()
    {
        await using var database=new Database(); database.Initialize(); var services=database.Services;
        var roles=services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role=new RamshaIdentityRole(Guid.NewGuid(),"Before");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read","R","Before");
        var auditCount=await services.GetRequiredService<IPermissionAuditRepository>().CountAsync();
        using(var parent=database.Work.Begin(new UnitOfWorkOptions{IsTransactional=true},requiresNew:true))
        {
            var tracked=await roles.FindByIdAsync(role.Id.ToString("D")); Assert.NotNull(tracked); tracked.Name="After";
            Assert.True((await roles.UpdateAsync(tracked)).Succeeded);
            await parent.SaveChangesAsync(); await parent.RollbackAsync();
        }
        var stored=await services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole,Guid>>().ReadOnlyAsync(x=>x.Id==role.Id);
        Assert.NotNull(stored); Assert.Equal("Before",stored.Name);
        Assert.True(await services.GetRequiredService<IRolePermissionGrantMaintenance>().HasRoleNameGrantsAsync("Before"));
        Assert.False(await services.GetRequiredService<IRolePermissionGrantMaintenance>().HasRoleNameGrantsAsync("After"));
        Assert.Equal(auditCount,await services.GetRequiredService<IPermissionAuditRepository>().CountAsync());
    }

    [ConnectionString("Permissions")]
    public sealed class Context(DbContextOptions<Context> options) : RamshaEFDbContext<Context>(options),
        IPermissionsDbContext, IOrganizationDbContext,
        IIdentityDbContext<RamshaIdentityUser,RamshaIdentityRole,Guid,RamshaIdentityUserRole<Guid>,RamshaIdentityRoleClaim<Guid>,RamshaIdentityUserClaim<Guid>,RamshaIdentityUserLogin<Guid>,RamshaIdentityUserToken<Guid>>
    {
        public DbSet<Permission> Permissions=>Set<Permission>();
        public DbSet<PermissionAuditLog> PermissionAuditLogs=>Set<PermissionAuditLog>();
        public DbSet<Company> Companies=>Set<Company>(); public DbSet<Branch> Branches=>Set<Branch>();
        public DbSet<CompanyGroup> CompanyGroups=>Set<CompanyGroup>();
        public DbSet<GlobalOrganizationAccess> GlobalOrganizationAccesses=>Set<GlobalOrganizationAccess>();
        public DbSet<UserCompanyAccess> UserCompanyAccesses=>Set<UserCompanyAccess>();
        public DbSet<UserBranchAccess> UserBranchAccesses=>Set<UserBranchAccess>();
        public DbSet<OrganizationRoleAssignment> OrganizationRoleAssignments=>Set<OrganizationRoleAssignment>();
        public DbSet<RamshaIdentityUser> Users=>Set<RamshaIdentityUser>(); public DbSet<RamshaIdentityRole> Roles=>Set<RamshaIdentityRole>();
        public DbSet<RamshaIdentityUserRole<Guid>> UserRoles=>Set<RamshaIdentityUserRole<Guid>>();
        public DbSet<RamshaIdentityRoleClaim<Guid>> RoleClaims=>Set<RamshaIdentityRoleClaim<Guid>>();
        public DbSet<RamshaIdentityUserClaim<Guid>> UserClaims=>Set<RamshaIdentityUserClaim<Guid>>();
        public DbSet<RamshaIdentityUserLogin<Guid>> UserLogins=>Set<RamshaIdentityUserLogin<Guid>>();
        public DbSet<RamshaIdentityUserToken<Guid>> UserTokens=>Set<RamshaIdentityUserToken<Guid>>();
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.ConfigureIdentity<RamshaIdentityUser,RamshaIdentityRole,Guid>();
            builder.ConfigureOrganization().ConfigurePermissions();
            base.OnModelCreating(builder);
        }
    }
    private sealed class Database : IAsyncDisposable
    {
        private readonly WebApplication app; private readonly IServiceScope scope;
        private readonly SqliteConnection connection=new("Data Source=:memory:"); private IUnitOfWork? unit;
        public IServiceProvider Services=>scope.ServiceProvider;
        public IUnitOfWorkManager Work=>Services.GetRequiredService<IUnitOfWorkManager>();
        public Database(bool permissions = true)
        {
            var builder=WebApplication.CreateBuilder(); builder.Configuration["ConnectionStrings:Permissions"]="Data Source=:memory:";
            builder.Services.AddRamsha(r => { r.AddIdentity(); if (permissions) r.AddOrganizationPermissions(); else r.AddOrganizationIdentity(); });
            builder.Services.AddScoped(_=>new DbContextOptionsBuilder<Context>().UseSqlite(connection).Options);
            builder.Services.AddRamshaDbContext<Context>(o=>o
                .ReplaceDbContext<IPermissionsDbContext>().ReplaceDbContext<IOrganizationDbContext>()
                .ReplaceDbContext<IIdentityDbContext<RamshaIdentityUser,RamshaIdentityRole,Guid,RamshaIdentityUserRole<Guid>,RamshaIdentityRoleClaim<Guid>,RamshaIdentityUserClaim<Guid>,RamshaIdentityUserLogin<Guid>,RamshaIdentityUserToken<Guid>>> ());
            builder.Services.AddTransient<PermissionWorkspaceTests.Definitions>();
            builder.Services.Configure<Ramsha.Authorization.RamshaPermissionOptions>(o=>o.DefinitionProviders.TryAdd<PermissionWorkspaceTests.Definitions>());
            app=builder.Build(); scope=app.Services.CreateScope();
        }
        public void Initialize() { connection.Open(); Services.GetRequiredService<Context>().Database.EnsureCreated(); unit=Work.Begin(new()); }
        public async ValueTask DisposeAsync(){unit?.Dispose();scope.Dispose();await app.DisposeAsync();await connection.DisposeAsync();}
    }
}
