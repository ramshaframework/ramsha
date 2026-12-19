using Ramsha.Permissions.Shared;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.Identity.Persistence;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions;
using Ramsha.Permissions.Persistence;
using Ramsha.Security.Claims;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class PermissionsIdentityIntegrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Direct_workspace_and_Identity_composition_keeps_global_roles_independent_of_registration_order(bool workspaceFirst)
    {
        await using var database = new Database(workspaceFirst: workspaceFirst); database.Initialize(); var services = database.Services;
        Assert.DoesNotContain(typeof(PermissionsApplicationModule).Assembly.GetReferencedAssemblies(), x =>
            x.Name!.StartsWith("Ramsha.Identity", StringComparison.Ordinal) || x.Name.StartsWith("Ramsha.Organization", StringComparison.Ordinal));
        Assert.False(services.GetRequiredService<IOptions<OrganizationDataOptions>>().Value.Enabled);
        Assert.Null(services.GetService<IOrganizationRoleAssignmentService>());
        Assert.IsType<ClaimsRolePermissionKeyProvider>(services.GetRequiredService<IRolePermissionKeyProvider>());
        Assert.IsNotType<DefaultUserFinder<Guid>>(services.GetRequiredService<IUserFinder<Guid>>());
        Assert.IsNotType<DefaultRoleFinder<Guid>>(services.GetRequiredService<IRoleFinder<Guid>>());
        var scopedRoles = Assert.IsType<DefaultScopedRoleAssignmentReader>(services.GetRequiredService<IScopedRoleAssignmentReader>());
        Assert.Empty(await scopedRoles.FindCompanyRoleIdsAsync(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Empty(await scopedRoles.FindBranchRoleIdsAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        Assert.Equal(new[] { "U", "R" }, services.GetRequiredService<PermissionProviderResolversManager>().PermissionResolvers.Select(x => x.GetProviderName()));
        Assert.IsType<RamshaIdentityRoleManager<RamshaIdentityRole, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>>>(services.GetRequiredService<RoleManager<RamshaIdentityRole>>());
    }

    [Fact]
    public async Task Framework_finders_read_projections_batches_live_lockout_exact_names_and_global_membership()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var users = services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>();
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>();
        var role = new RamshaIdentityRole(Guid.NewGuid(), "Manager"); Assert.True((await roles.CreateAsync(role)).Succeeded);
        var user = User("Alice"); user.AddRole(role.Id); user.LockoutEnabled = true; user.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1);
        await users.AddAsync(user); await database.Work.Current!.SaveChangesAsync();
        var userFinder = services.GetRequiredService<IUserFinder<Guid>>();
        var roleFinder = services.GetRequiredService<IRoleFinder<Guid>>();
        var found = await userFinder.FindAsync(user.Id); Assert.NotNull(found); Assert.True(found.IsLockedOut);
        Assert.Equal(user.Email, found.Email);
        Assert.True(await userFinder.HasRoleAsync(user.Id, role.Id));
        Assert.False(await userFinder.HasRoleAsync(Guid.NewGuid(), role.Id));
        Assert.Equal(role.Id, (await roleFinder.FindByNameAsync("Manager"))!.Id);
        Assert.Null(await roleFinder.FindByNameAsync("manager"));
        Assert.Single(await userFinder.SearchAsync("Alice", 200));
        Assert.Single(await userFinder.SearchAsync("  ", 1));
        Assert.Single(await userFinder.FindByIdsAsync(new[] { user.Id, user.Id, Guid.NewGuid() }));
        Assert.Single(await roleFinder.FindByIdsAsync(new[] { role.Id, role.Id }));
        user.LockoutEnd = DateTimeOffset.UtcNow.AddHours(-1); await database.Work.Current!.SaveChangesAsync();
        Assert.False((await userFinder.FindAsync(user.Id))!.IsLockedOut);
        var many = Enumerable.Range(0, 205).Select(i => User($"Batch{i:D3}")).ToArray();
        await users.AddRangeAsync(many); await database.Work.Current!.SaveChangesAsync();
        Assert.Equal(200, (await userFinder.SearchAsync("Batch", int.MaxValue)).Count);
        Assert.Single(await userFinder.SearchAsync("Batch", 0));
        Assert.Equal(205, (await userFinder.FindByIdsAsync(many.Select(x => x.Id).ToArray())).Count);
        Assert.Empty(await userFinder.FindByIdsAsync(Array.Empty<Guid>()));
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => userFinder.SearchAsync(null, 10, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => roleFinder.FindByIdsAsync(Array.Empty<Guid>(), cancellation.Token));
        Assert.Equal(found.Id, (await userFinder.FindAsync(user.Id))!.Id);
    }

    [Fact]
    public async Task Standalone_role_rename_and_delete_leave_permission_grants_unchanged()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role = new RamshaIdentityRole(Guid.NewGuid(), "Before");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read", "R", "Before");
        var loaded = await roles.FindByIdAsync(role.Id.ToString()); Assert.NotNull(loaded); loaded.Name = "After";
        Assert.True((await roles.UpdateAsync(loaded)).Succeeded);
        await database.Work.Current!.SaveChangesAsync();
        var grants = services.GetRequiredService<IPermissionRepository>();
        Assert.True(await grants.AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "Before"));
        Assert.False(await grants.AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "After"));
        Assert.Equal("After", (await services.GetRequiredService<IRoleFinder<Guid>>().FindAsync(role.Id))!.Name);
        var count = await services.GetRequiredService<IPermissionAuditRepository>().CountAsync();
        Assert.True((await roles.DeleteAsync(loaded)).Succeeded);
        Assert.True(await grants.AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == "Before"));
        Assert.Equal(count, await services.GetRequiredService<IPermissionAuditRepository>().CountAsync());
    }

    [Fact]
    public async Task Global_UserRole_membership_prevents_indirect_self_escalation_even_without_role_claims()
    {
        await using var database = new Database(); database.Initialize(); var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role = new RamshaIdentityRole(Guid.NewGuid(), "OwnRole");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        var user = User("Actor"); user.AddRole(role.Id);
        await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().AddAsync(user);
        await database.Work.Current!.SaveChangesAsync();
        var manager = services.GetRequiredService<IPermissionManager>();
        await manager.AssignAsync(PermissionManagementPermissions.ManageGlobal, "U", user.Id.ToString("D"));
        using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString("D")) }, "test")));
        var permissions = services.GetRequiredService<IPermissionsService>();
        await Assert.ThrowsAsync<RamshaErrorException>(() => permissions.AssignAsync("test:read", "R", "OwnRole"));
        await manager.AssignAsync("test:read", "U", user.Id.ToString("D"));
        Assert.True((await permissions.AssignAsync("test:read", "R", "OwnRole")).Succeeded);
    }

    [Fact]
    public async Task Failing_dependent_cleanup_rolls_back_role_and_grants_and_publishes_no_success()
    {
        await using var database = new Database(failDeletion: true); database.Initialize(); var services = database.Services;
        var roles = services.GetRequiredService<RoleManager<RamshaIdentityRole>>(); var role = new RamshaIdentityRole(Guid.NewGuid(), "Preserved");
        Assert.True((await roles.CreateAsync(role)).Succeeded);
        await database.Work.Current!.SaveChangesAsync();
        await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read", "R", role.Name);
        var count = await services.GetRequiredService<IPermissionAuditRepository>().CountAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => roles.DeleteAsync(role));
        Assert.NotNull(await services.GetRequiredService<IRoleFinder<Guid>>().FindAsync(role.Id));
        Assert.True(await services.GetRequiredService<IPermissionRepository>().AnyAsync(x => x.ProviderName == "R" && x.ProviderKey == role.Name));
        Assert.Equal(count, await services.GetRequiredService<IPermissionAuditRepository>().CountAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Framework_finders_support_configured_non_Guid_Identity_keys_without_the_permission_bridge(bool strings)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.PrepareOptions<RamshaTypeReplacementOptions>(o =>
        {
            if (strings) o.ReplaceIdentityEntities<StringUser, StringRole, string>();
            else o.ReplaceIdentityEntities<IntUser, IntRole, int>();
        });
        builder.Services.AddRamsha(r => r.AddIdentity());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        if (strings)
        {
            Assert.IsNotType<DefaultUserFinder<string>>(scope.ServiceProvider.GetRequiredService<IUserFinder<string>>());
            Assert.IsNotType<DefaultRoleFinder<string>>(scope.ServiceProvider.GetRequiredService<IRoleFinder<string>>());
        }
        else
        {
            Assert.IsNotType<DefaultUserFinder<int>>(scope.ServiceProvider.GetRequiredService<IUserFinder<int>>());
            Assert.IsNotType<DefaultRoleFinder<int>>(scope.ServiceProvider.GetRequiredService<IRoleFinder<int>>());
        }
        Assert.IsType<DefaultScopedRoleAssignmentReader>(scope.ServiceProvider.GetRequiredService<IScopedRoleAssignmentReader>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Explicit_application_finders_win_before_or_after_Identity_registration(bool before)
    {
        var users = Mock.Of<IUserFinder<Guid>>(); var roles = Mock.Of<IRoleFinder<Guid>>();
        var builder = WebApplication.CreateBuilder();
        if (before) { builder.Services.AddSingleton(users); builder.Services.AddSingleton(roles); }
        builder.Services.AddRamsha(r => r.AddIdentity().AddPermissions());
        if (!before) { builder.Services.AddSingleton(users); builder.Services.AddSingleton(roles); }
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.Same(users, scope.ServiceProvider.GetRequiredService<IUserFinder<Guid>>());
        Assert.Same(roles, scope.ServiceProvider.GetRequiredService<IRoleFinder<Guid>>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Identity_finders_override_only_defaults_regardless_of_framework_registration_order(bool frameworkFirst)
    {
        var builder = WebApplication.CreateBuilder();
        if (frameworkFirst)
        {
            builder.Services.AddCommonDomainServices();
            builder.Services.AddTransient<IUserFinder<Guid>, DefaultUserFinder<Guid>>();
            builder.Services.AddTransient<IRoleFinder<Guid>, DefaultRoleFinder<Guid>>();
        }
        builder.Services.AddRamsha(r => r.AddIdentity());
        if (!frameworkFirst) builder.Services.AddCommonDomainServices();
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        Assert.IsNotType<DefaultUserFinder<Guid>>(scope.ServiceProvider.GetRequiredService<IUserFinder<Guid>>());
        Assert.IsNotType<DefaultRoleFinder<Guid>>(scope.ServiceProvider.GetRequiredService<IRoleFinder<Guid>>());
    }

    [Fact]
    public async Task Framework_finders_fail_closed_without_Identity_and_honor_cancellation()
    {
        var services = new ServiceCollection(); services.AddCommonDomainServices();
        await using var provider = services.BuildServiceProvider();
        var users = provider.GetRequiredService<IUserFinder<Guid>>();
        var roles = provider.GetRequiredService<IRoleFinder<Guid>>();
        Assert.Null(await users.FindAsync(Guid.NewGuid()));
        Assert.False(await users.ExistsAsync(Guid.NewGuid()));
        Assert.False(await users.HasRoleAsync(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Empty(await users.SearchAsync(null, 200));
        Assert.Empty(await users.FindByIdsAsync(new[] { Guid.NewGuid() }));
        Assert.Null(await roles.FindAsync(Guid.NewGuid()));
        Assert.Null(await roles.FindByNameAsync("Admin"));
        Assert.Empty(await roles.SearchAsync(null, 200));
        Assert.Empty(await roles.FindByIdsAsync(new[] { Guid.NewGuid() }));
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => users.ExistsAsync(Guid.NewGuid(), cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => roles.FindByIdsAsync(Array.Empty<Guid>(), cancelled.Token));
    }

    [Fact]
    public async Task Workspace_without_a_user_finder_denies_management_before_reading_grants()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddRamsha(r => r.AddPermissions());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.IsType<DefaultUserFinder<Guid>>(services.GetRequiredService<IUserFinder<Guid>>());
        using var principal = services.GetRequiredService<IPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString("D"))], "test")));
        var error = await Assert.ThrowsAsync<RamshaErrorException>(() => services.GetRequiredService<IPermissionManagementAuthorizer>()
            .AuthorizeAsync(new(PermissionManagementOperation.ReadCatalog)));
        Assert.Equal(RamshaResultStatus.Forbidden, error.Status);
    }

    public sealed class StringUser : RamshaIdentityUser<string> { }
    public sealed class StringRole : RamshaIdentityRole<string> { }
    public sealed class IntUser : RamshaIdentityUser<int> { }
    public sealed class IntRole : RamshaIdentityRole<int> { }

    public sealed class FailingDeletion : IIdentityRoleDeletionHandler<Guid>
    {
        public Task OnDeletingAsync(Guid roleId, CancellationToken cancellationToken = default) => throw new InvalidOperationException("cleanup failed");
    }

    private static RamshaIdentityUser User(string name) => new(Guid.NewGuid(), name)
    { Email = name + "@example.test", NormalizedUserName = name.ToUpperInvariant(), PasswordHash = "private-hash", SecurityStamp = "private-stamp" };

    [ConnectionString("Permissions")]
    public sealed class Context(DbContextOptions<Context> options) : RamshaEFDbContext<Context>(options), IPermissionsDbContext,
        IIdentityDbContext<RamshaIdentityUser, RamshaIdentityRole, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>, RamshaIdentityUserClaim<Guid>, RamshaIdentityUserLogin<Guid>, RamshaIdentityUserToken<Guid>>
    {
        public DbSet<Permission> Permissions => Set<Permission>(); public DbSet<PermissionAuditLog> PermissionAuditLogs => Set<PermissionAuditLog>();
        public DbSet<RamshaIdentityUser> Users => Set<RamshaIdentityUser>(); public DbSet<RamshaIdentityRole> Roles => Set<RamshaIdentityRole>();
        public DbSet<RamshaIdentityUserRole<Guid>> UserRoles => Set<RamshaIdentityUserRole<Guid>>();
        public DbSet<RamshaIdentityRoleClaim<Guid>> RoleClaims => Set<RamshaIdentityRoleClaim<Guid>>();
        public DbSet<RamshaIdentityUserClaim<Guid>> UserClaims => Set<RamshaIdentityUserClaim<Guid>>();
        public DbSet<RamshaIdentityUserLogin<Guid>> UserLogins => Set<RamshaIdentityUserLogin<Guid>>();
        public DbSet<RamshaIdentityUserToken<Guid>> UserTokens => Set<RamshaIdentityUserToken<Guid>>();
        protected override void OnModelCreating(ModelBuilder builder)
        { builder.ConfigureIdentity<RamshaIdentityUser, RamshaIdentityRole, Guid>().ConfigurePermissions(); base.OnModelCreating(builder); }
    }

    private sealed class Database : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly WebApplication app; private readonly IServiceScope scope; private IUnitOfWork? unit;
        public IServiceProvider Services => scope.ServiceProvider;
        public IUnitOfWorkManager Work => Services.GetRequiredService<IUnitOfWorkManager>();
        public Database(bool failDeletion = false, bool workspaceFirst = false)
        {
            var builder = WebApplication.CreateBuilder(); builder.Configuration["ConnectionStrings:Permissions"] = "Data Source=:memory:";
            builder.Services.AddRamsha(r =>
            {
                if (workspaceFirst) r.AddPermissions().AddIdentity();
                else r.AddIdentity().AddPermissions();
            });
            builder.Services.AddScoped(_ => new DbContextOptionsBuilder<Context>().UseSqlite(connection).Options);
            builder.Services.AddRamshaDbContext<Context>(o => o.ReplaceDbContext<IPermissionsDbContext>()
                .ReplaceDbContext<IIdentityDbContext<RamshaIdentityUser, RamshaIdentityRole, Guid, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>, RamshaIdentityUserClaim<Guid>, RamshaIdentityUserLogin<Guid>, RamshaIdentityUserToken<Guid>>>());
            if (failDeletion) builder.Services.AddScoped<IIdentityRoleDeletionHandler<Guid>, FailingDeletion>();
            builder.Services.AddTransient<WorkspaceTestDefinitions>();
            builder.Services.Configure<RamshaPermissionOptions>(o => o.DefinitionProviders.TryAdd<WorkspaceTestDefinitions>());
            app = builder.Build(); scope = app.Services.CreateScope();
        }
        public void Initialize() { connection.Open(); Services.GetRequiredService<Context>().Database.EnsureCreated(); unit = Work.Begin(new()); }
        public async ValueTask DisposeAsync() { unit?.Dispose(); scope.Dispose(); await app.DisposeAsync(); await connection.DisposeAsync(); }
    }
}

file sealed class WorkspaceTestDefinitions : IPermissionDefinitionProvider
{
    public void Define(IPermissionDefinitionContext context)
        => context.Group("workspaceTests", group => group.Permission("test:read"));
}
