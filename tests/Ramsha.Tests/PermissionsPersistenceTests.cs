using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class PermissionsPersistenceTests
{
    [Fact]
    public async Task Default_permissions_context_maps_grants_and_audit_with_the_existing_table_and_index_names()
    {
        var builder = WebApplication.CreateBuilder(); builder.Services.AddRamsha(r => r.AddPermissions());
        builder.Services.AddScoped(_ => new DbContextOptionsBuilder<PermissionsDbContext>().UseSqlite("Data Source=:memory:").Options);
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PermissionsDbContext>();
        Assert.Equal("Permissions", context.Model.FindEntityType(typeof(Permission))!.GetTableName());
        var audit = context.Model.FindEntityType(typeof(PermissionAuditLog)); Assert.NotNull(audit);
        Assert.Equal("PermissionAuditLogs", audit.GetTableName());
        Assert.Equal(150, audit.FindProperty(nameof(PermissionAuditLog.Operation))!.GetMaxLength());
        Assert.Equal(1000, audit.FindProperty(nameof(PermissionAuditLog.ProviderKey))!.GetMaxLength());
        Assert.Contains(audit.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(new[] { "CompanyId", "BranchId", "TimestampUtc" }));
        Assert.DoesNotContain(typeof(PermissionsDbContext).Assembly.GetTypes(), x =>
            x.Name is "IPermissionWorkspaceDbContext" or "PermissionWorkspaceDbContext");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task One_contract_replacement_routes_both_repositories_to_the_same_context_and_transaction(bool workspace, bool commit)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Permissions"] = "Data Source=:memory:";
        builder.Services.AddRamsha(r => { if (workspace) r.AddPermissionsWorkspace(); else r.AddPermissions(); });
        builder.Services.AddScoped(_ => new DbContextOptionsBuilder<AppPermissionsContext>().UseSqlite(connection).Options);
        builder.Services.AddRamshaDbContext<AppPermissionsContext>(options => options.ReplaceDbContext<IPermissionsDbContext>());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope(); var services = scope.ServiceProvider;
        await services.GetRequiredService<AppPermissionsContext>().Database.EnsureCreatedAsync();
        var work = services.GetRequiredService<IUnitOfWorkManager>();
        var provider = services.GetRequiredService<IDbContextProvider<IPermissionsDbContext>>();
        var grants = services.GetRequiredService<IPermissionRepository>();
        var audit = services.GetRequiredService<IPermissionAuditRepository>();
        using (var unit = work.Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true))
        {
            var context = Assert.IsType<AppPermissionsContext>(await provider.GetDbContextAsync());
            await grants.AddAsync(new Permission { Id = Guid.NewGuid(), Name = "test:read", ProviderName = "U", ProviderKey = "user" });
            await audit.AddAsync(new PermissionAuditLog(Guid.NewGuid(), DateTime.UtcNow, null, null, "test", "U", "user",
                null, null, null, null, null, null, true, null, null));
            Assert.Same(context, await provider.GetDbContextAsync());
            Assert.Single(context.ChangeTracker.Entries<Permission>());
            Assert.Single(context.ChangeTracker.Entries<PermissionAuditLog>());
            await unit.SaveChangesAsync();
            if (commit) await unit.CompleteAsync(); else await unit.RollbackAsync();
        }
        using (var unit = work.Begin(new(), requiresNew: true))
        {
            Assert.Equal(commit ? 1 : 0, (await grants.ReadOnlyListAsync()).Count);
            Assert.Equal(commit ? 1 : 0, (await audit.ReadOnlyListAsync()).Count);
        }
    }

    [ConnectionString("Permissions")]
    public sealed class AppPermissionsContext(DbContextOptions<AppPermissionsContext> options)
        : RamshaEFDbContext<AppPermissionsContext>(options), IPermissionsDbContext
    {
        public DbSet<Permission> Permissions => Set<Permission>();
        public DbSet<PermissionAuditLog> PermissionAuditLogs => Set<PermissionAuditLog>();
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.ConfigurePermissions();
        }
    }
}
