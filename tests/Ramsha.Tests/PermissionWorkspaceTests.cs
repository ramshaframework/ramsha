using Ramsha.Permissions.Identity;
using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Organization;
using Ramsha.Permissions.Persistence;
using Ramsha.Permissions.Shared;
using Ramsha.Security.Claims;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public class PermissionWorkspaceTests
{
    [Fact]
    public void Scope_codec_is_canonical_and_preserves_exact_role_names()
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var key = ScopedPermissionKey.BuildUserCompanyBranch(user, company, branch);
        Assert.True(ScopedPermissionKey.TryParseUserCompanyBranch(key, out var u, out var c, out var b));
        Assert.Equal((user, company, branch), (u,c,b));
        Assert.False(ScopedPermissionKey.TryParseUserCompanyBranch(key + "|extra:value", out _, out _, out _));
        Assert.False(ScopedPermissionKey.TryParseUserCompanyBranch(key.ToUpperInvariant(), out _, out _, out _));
        Assert.False(ScopedPermissionKey.TryParseUserCompany(key, out _, out _));
        Assert.Equal("SalesManager", ScopedPermissionKey.BuildRole("SalesManager"));
    }

    [Fact]
    public async Task Plain_permissions_does_not_activate_workspace_or_scoped_providers()
    {
        var builder = WebApplication.CreateBuilder(); builder.Services.AddRamsha(r => r.AddPermissions());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope(); var services = scope.ServiceProvider;
        Assert.False(services.GetRequiredService<IOptions<PermissionWorkspaceOptions>>().Value.Enabled);
        Assert.Null(services.GetService<IEffectivePermissionsService>());
        Assert.Null(services.GetService<IPermissionGrantChangeHandler>());
        Assert.DoesNotContain(services.GetRequiredService<PermissionProviderResolversManager>().PermissionResolvers, x => x.GetProviderName() is "UC" or "UCB");
    }

    [Fact]
    public async Task Organization_integration_registers_directory_scope_providers_role_policy_and_maintenance_manager()
    {
        var builder = WebApplication.CreateBuilder(); builder.Services.AddRamsha(r => r.AddIdentity().AddOrganizationPermissions());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope(); var services = scope.ServiceProvider;
        Assert.True(services.GetRequiredService<IOptions<PermissionWorkspaceOptions>>().Value.Enabled);
        Assert.IsNotType<DefaultUserFinder<Guid>>(services.GetRequiredService<IUserFinder<Guid>>());
        Assert.IsAssignableFrom<PermissionAwareRoleManager<RamshaIdentityRole, RamshaIdentityUserRole<Guid>, RamshaIdentityRoleClaim<Guid>>>(services.GetRequiredService<RoleManager<RamshaIdentityRole>>());
        Assert.Single(services.GetServices<IOrganizationRoleAssignmentPolicy>());
        Assert.Equal(new[] { "U", "R", "RC", "RCB", "UC", "UCB" }, services.GetRequiredService<PermissionProviderResolversManager>().PermissionResolvers.Select(x => x.GetProviderName()).Distinct(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Configured_management_root_drives_definitions_authorization_and_reserved_delegation()
    {
        await using var database=new WorkspaceDatabase(scoped:true,permissionName:"security:permissions"); await database.Initialize();
        var services=database.Services; var definitions=services.GetRequiredService<IPermissionDefinitionManager>();
        Assert.NotNull(await definitions.GetPermissionAsync("security:permissions"));
        Assert.NotNull(await definitions.GetPermissionAsync("security:permissions:manageGlobal"));
        Assert.Null(await definitions.GetPermissionAsync(PermissionManagementPermissions.ManageGlobal));
        var manager=services.GetRequiredService<IPermissionManager>();
        Assert.True((await manager.AssignAsync("security:permissions:manageGlobal","U",database.ActorId.ToString("D"))).Succeeded);
        Assert.True((await services.GetRequiredService<IPermissionsService>().AssignAsync("test:read","U",database.OtherId.ToString("D"))).Succeeded);
        await manager.RevokeAsync("security:permissions:manageGlobal","U",database.ActorId.ToString("D"));
        await Assert.ThrowsAsync<RamshaErrorException>(()=>services.GetRequiredService<IPermissionsService>().AssignAsync("test:read","U",database.OtherId.ToString("D")));
        var company=Guid.NewGuid(); var branch=Guid.NewGuid();
        database.Access.Setup(x=>x.HasScopeAccessAsync(database.ActorId,company,branch,It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await manager.AssignAsync("security:permissions:manage","U",database.ActorId.ToString("D"));
        await services.GetRequiredService<IPermissionRepository>().AddAsync(new Permission{Id=Guid.NewGuid(),Name="security:permissions:manageGlobal",ProviderName="RCB",ProviderKey=ScopedPermissionKey.BuildRoleCompanyBranch("Reserved",company,branch)});
        await services.GetRequiredService<IUnitOfWorkManager>().Current!.SaveChangesAsync();
        await Assert.ThrowsAsync<RamshaErrorException>(()=>services.GetRequiredService<IScopedRoleAssignmentAuthorizer>().AuthorizeWriteAsync(
            database.ActorId,database.OtherId,Guid.NewGuid(),"Reserved",company,branch,true));
    }

    [Fact]
    public async Task Preload_groups_targets_and_does_not_cache_failed_or_cancelled_queries()
    {
        var rows = new List<Permission> { new() { Name = "one", ProviderName = "U", ProviderKey = "a" } };
        var repository = new Mock<IPermissionRepository>(); var calls = 0; var fail = true;
        repository.Setup(x => x.ReadOnlyListAsync(It.IsAny<Expression<Func<Permission,bool>>>(), null, It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<Permission,bool>> predicate, IEnumerable<Expression<Func<Permission,object>>>? _, CancellationToken token) =>
            {
                calls++; if (fail) throw new OperationCanceledException(token);
                return Task.FromResult<IReadOnlyList<Permission>>(rows.Where(predicate.Compile()).ToArray());
            });
        var store = new RequestScopedPermissionStore(repository.Object);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.PreloadAsync([("U", "a"), ("U", "empty")]));
        fail = false; await store.PreloadAsync([("U", "a"), ("U", "empty")]);
        Assert.True(await store.IsAssignedAsync("one", "U", "a"));
        Assert.False(await store.IsAssignedAsync("one", "U", "empty")); Assert.Equal(2, calls);
        store.Clear(); Assert.True(await store.IsAssignedAsync("one", "U", "a")); Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Manager_commits_clear_cached_grants_bump_revision_and_record_audit()
    {
        await using var database = new WorkspaceDatabase(); await database.Initialize();
        var services = database.Services; var user = database.ActorId;
        var manager = services.GetRequiredService<IPermissionManager>();
        var store = services.GetRequiredService<IPermissionStore>(); var revision = services.GetRequiredService<IPermissionRevisionReader>();
        var before = await revision.GetRevisionAsync(user, null);
        Assert.False(await store.IsAssignedAsync("test:read", "U", user.ToString("D")));
        Assert.True((await manager.AssignAsync("test:read", "U", user.ToString("D"))).Succeeded);
        Assert.True(await store.IsAssignedAsync("test:read", "U", user.ToString("D")));
        Assert.NotEqual(before, await revision.GetRevisionAsync(user, null));
        var audit = await services.GetRequiredService<IPermissionAuditRepository>().ReadOnlyListAsync();
        Assert.Single(audit); Assert.True(audit[0].Succeeded); Assert.Equal(user, audit[0].TargetUserId);
        Assert.True((await manager.RevokeAsync("test:read", "U", user.ToString("D"))).Succeeded);
        Assert.False(await store.IsAssignedAsync("test:read", "U", user.ToString("D")));
    }

    [Fact]
    public async Task Direct_user_global_authority_is_required_and_self_escalation_is_rejected()
    {
        await using var database = new WorkspaceDatabase(); await database.Initialize();
        var services = database.Services; var authorizer = services.GetRequiredService<IPermissionManagementAuthorizer>();
        var key = database.OtherId.ToString("D");
        await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(new(PermissionManagementOperation.UpdateAssignments,"U",key,[new("test:read",true)])));
        await database.GrantGlobalManagement();
        await authorizer.AuthorizeAsync(new(PermissionManagementOperation.UpdateAssignments,"U",key,[new("test:read",true)]));
        await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(new(PermissionManagementOperation.UpdateAssignments,"U",database.ActorId.ToString("D"),[new("test:read",true)])));
    }

    [Fact]
    public async Task Bootstrap_claim_is_not_an_authorization_bypass_and_failure_is_audited()
    {
        await using var database = new WorkspaceDatabase(); await database.Initialize();
        ((ClaimsIdentity)database.Actor.Identity!).AddClaim(new("ramsha:permissions:manage", "true"));
        var service = database.Services.GetRequiredService<IPermissionsService>();
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.AssignAsync("test:read", "U", database.OtherId.ToString("D")));
        var rows = await database.Services.GetRequiredService<IPermissionAuditRepository>().ReadOnlyListAsync();
        Assert.Single(rows); Assert.False(rows[0].Succeeded);
    }

    [Fact]
    public async Task Role_maintenance_preserves_role_name_keys_and_merges_duplicates_only_on_commit()
    {
        await using var database = new WorkspaceDatabase(); await database.Initialize();
        var manager = database.Services.GetRequiredService<IPermissionManager>();
        await manager.AssignAsync("test:read", "R", "Old"); await manager.AssignAsync("test:read", "R", "New");
        var maintenance = database.Services.GetRequiredService<IRolePermissionGrantMaintenance>();
        Assert.True(await maintenance.HasRoleNameGrantsAsync("Old"));
        Assert.Equal(1, await maintenance.RenameRoleGrantsAsync("Old", "New"));
        Assert.False(await maintenance.HasRoleNameGrantsAsync("Old"));
        var grants = await database.Services.GetRequiredService<IPermissionRepository>().ReadOnlyListAsync();
        Assert.Single(grants); Assert.Equal("New", grants[0].ProviderKey);
        Assert.Equal(1, await maintenance.DeleteRoleGrantsAsync("New"));
    }

    [Fact]
    public async Task Snapshot_uses_real_checker_and_requires_all_branches_for_branchless_scope()
    {
        await using var database = new WorkspaceDatabase(); await database.Initialize();
        await database.Services.GetRequiredService<IPermissionManager>().AssignAsync("test:read", "U", database.ActorId.ToString("D"));
        var snapshots = database.Services.GetRequiredService<IEffectivePermissionsService>();
        var result = await snapshots.GetForCurrentUserAsync(new() { Permissions = ["test:read", "unknown"] });
        Assert.True(result.Succeeded);
        var company = Guid.NewGuid();
        database.Access.Setup(x => x.HasScopeAccessAsync(database.ActorId,company,null,It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var denied = await snapshots.GetForCurrentUserAsync(new(){CompanyId=company});
        Assert.False(denied.Succeeded); Assert.Equal(RamshaResultStatus.Forbidden,denied.Status);
    }

    [Fact]
    public async Task Role_maintenance_rollback_does_not_publish_a_success_or_revision()
    {
        await using var database = new WorkspaceDatabase(); await database.Initialize();
        var services = database.Services;
        await services.GetRequiredService<IPermissionManager>().AssignAsync("test:read", "R", "Old");
        var revision = services.GetRequiredService<IPermissionRevisionReader>();
        var before = await revision.GetRevisionAsync(database.ActorId, null);
        var count = await services.GetRequiredService<IPermissionAuditRepository>().CountAsync();
        using (var parent = services.GetRequiredService<IUnitOfWorkManager>().Begin(new UnitOfWorkOptions { IsTransactional = true }, requiresNew: true))
        {
            await services.GetRequiredService<IRolePermissionGrantMaintenance>().RenameRoleGrantsAsync("Old", "New");
            await parent.SaveChangesAsync();
            Assert.Equal(before, await revision.GetRevisionAsync(database.ActorId, null));
            await parent.RollbackAsync();
        }
        Assert.True(await services.GetRequiredService<IRolePermissionGrantMaintenance>().HasRoleNameGrantsAsync("Old"));
        Assert.Equal(count, await services.GetRequiredService<IPermissionAuditRepository>().CountAsync());
        Assert.Equal(before, await revision.GetRevisionAsync(database.ActorId, null));
    }

    [Fact]
    public async Task Audit_scope_filter_is_applied_before_take()
    {
        await using var database=new WorkspaceDatabase(); await database.Initialize(); var services=database.Services;
        var company=Guid.NewGuid(); var foreign=Guid.NewGuid();
        database.Access.Setup(x=>x.GetAccessibleCompaniesAsync(database.ActorId,It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]{new OrganizationScopeCompanyInfo(company,"A","Allowed",true)});
        database.Access.Setup(x=>x.HasAllBranchesAccessAsync(database.ActorId,company,It.IsAny<CancellationToken>())).ReturnsAsync(true);
        database.Access.Setup(x=>x.HasScopeAccessAsync(database.ActorId,company,null,It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await services.GetRequiredService<IPermissionManager>().AssignAsync(PermissionManagementPermissions.Default,"U",database.ActorId.ToString("D"));
        var repository=services.GetRequiredService<IPermissionAuditRepository>();
        for(var i=0;i<210;i++) await repository.AddAsync(new PermissionAuditLog(Guid.NewGuid(),DateTime.UtcNow,null,null,"foreign",null,null,null,null,null,foreign,null,null,true,null,null));
        await repository.AddAsync(new PermissionAuditLog(Guid.NewGuid(),DateTime.UtcNow.AddDays(-1),null,null,"allowed",null,null,null,null,null,company,null,null,true,null,null));
        await services.GetRequiredService<IUnitOfWorkManager>().Current!.SaveChangesAsync();
        var result=await services.GetRequiredService<IPermissionAuditQueryService>().GetListAsync(new(){Take=1});
        Assert.True(result.Succeeded);
        // The only older authorized row must survive a page full of newer foreign rows.
        Assert.Contains("allowed",System.Text.Json.JsonSerializer.Serialize(result));
        Assert.DoesNotContain("foreign",System.Text.Json.JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task Delegated_manager_is_limited_to_target_scope_held_grants_and_non_self_targets()
    {
        await using var database=new WorkspaceDatabase(scoped:true); await database.Initialize(); var services=database.Services;
        var company=Guid.NewGuid(); var branch=Guid.NewGuid();
        database.Access.Setup(x=>x.GetCompanyAsync(company,It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationScopeCompanyInfo(company,"A","A",true));
        database.Access.Setup(x=>x.GetBranchAsync(company,branch,It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationScopeBranchInfo(branch,company,"B","B",true));
        database.Access.Setup(x=>x.HasScopeAccessAsync(It.IsAny<Guid>(),company,branch,It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var manager=services.GetRequiredService<IPermissionManager>();
        await manager.AssignAsync(PermissionManagementPermissions.Manage,"U",database.ActorId.ToString("D"));
        await manager.AssignAsync("test:read","U",database.ActorId.ToString("D"));
        var service=services.GetRequiredService<IPermissionsService>();
        var key=ScopedPermissionKey.BuildUserCompanyBranch(database.OtherId,company,branch);
        Assert.True((await service.AssignAsync("test:read","UCB",key)).Succeeded);
        await Assert.ThrowsAsync<RamshaErrorException>(()=>service.AssignAsync("test:unheld","UCB",key));
        await Assert.ThrowsAsync<RamshaErrorException>(()=>service.AssignAsync("test:read","UCB",ScopedPermissionKey.BuildUserCompanyBranch(database.ActorId,company,branch)));
        await Assert.ThrowsAsync<RamshaErrorException>(()=>service.AssignAsync("test:read","U",database.OtherId.ToString("D")));
        var principal=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,database.OtherId.ToString("D"))],"test"));
        var current=services.GetRequiredService<ICurrentOrganization>(); var checker=services.GetRequiredService<IPermissionChecker>();
        using(current.Change(company,branch)) Assert.True(await checker.IsAssignedAsync(principal,"test:read"));
        using(current.Change(company,Guid.NewGuid())) Assert.False(await checker.IsAssignedAsync(principal,"test:read"));
        using(current.Change(company)) Assert.False(await checker.IsAssignedAsync(principal,"test:read"));
        // A stale/shared R row must not bypass the delegated assignment ceiling.
        await services.GetRequiredService<IPermissionRepository>().AddAsync(new Permission{Id=Guid.NewGuid(),Name=PermissionManagementPermissions.ManageGlobal,ProviderName="RCB",ProviderKey=ScopedPermissionKey.BuildRoleCompanyBranch("Elevated",company,branch)});
        await services.GetRequiredService<IUnitOfWorkManager>().Current!.SaveChangesAsync();
        await Assert.ThrowsAsync<RamshaErrorException>(()=>services.GetRequiredService<IScopedRoleAssignmentAuthorizer>().AuthorizeWriteAsync(
            database.ActorId,database.OtherId,Guid.NewGuid(),"Elevated",company,branch,true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Shared_scoped_target_policy_preserves_all_branches_ceiling_and_stale_grant_revocation(bool branchScoped)
    {
        await using var database = new WorkspaceDatabase(scoped: true); await database.Initialize();
        var services = database.Services; var company = Guid.NewGuid(); Guid? branch = branchScoped ? Guid.NewGuid() : null;
        database.Access.Setup(x => x.GetCompanyAsync(company, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationScopeCompanyInfo(company, "A", "A", true));
        if (branch.HasValue)
            database.Access.Setup(x => x.GetBranchAsync(company, branch.Value, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationScopeBranchInfo(branch.Value, company, "B", "B", true));
        database.Access.Setup(x => x.HasScopeAccessAsync(It.IsAny<Guid>(), company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var manager = services.GetRequiredService<IPermissionManager>();
        await manager.AssignAsync(PermissionManagementPermissions.Manage, "U", database.ActorId.ToString("D"));
        await manager.AssignAsync("test:read", "U", database.ActorId.ToString("D"));
        var service = services.GetRequiredService<IPermissionsService>();
        var provider = branchScoped ? "UCB" : "UC";
        var key = branch.HasValue ? ScopedPermissionKey.BuildUserCompanyBranch(database.OtherId, company, branch.Value)
            : ScopedPermissionKey.BuildUserCompany(database.OtherId, company);
        if (!branchScoped)
        {
            // Mere company membership must not permit company-wide delegation.
            await Assert.ThrowsAsync<RamshaErrorException>(() => service.AssignAsync("test:read", provider, key));
            database.Access.Setup(x => x.HasAllBranchesAccessAsync(database.ActorId, company, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            services.GetRequiredService<IPermissionEvaluationCacheInvalidator>().Clear();
        }
        Assert.True((await service.AssignAsync("test:read", provider, key)).Succeeded);
        database.Access.Setup(x => x.HasScopeAccessAsync(database.OtherId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        services.GetRequiredService<IPermissionEvaluationCacheInvalidator>().Clear();
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.AssignAsync("test:read", provider, key));
        Assert.True((await service.RevokeAsync("test:read", provider, key)).Succeeded);
        Assert.False(await services.GetRequiredService<IPermissionStore>().IsAssignedAsync("test:read", provider, key));
    }

    [Fact]
    public async Task Trusted_seeder_is_explicit_idempotent_and_respects_provider_eligibility()
    {
        await using var database = new WorkspaceDatabase(); await database.Initialize();
        var seeder = database.Services.GetRequiredService<IDefaultAdminPermissionSeeder>();
        var first = await seeder.SeedAsync(database.ActorId,"Admin");
        Assert.True(first.UserPermissionsAdded > 0); Assert.True(first.RolePermissionsAdded > 0);
        var second = await seeder.SeedAsync(database.ActorId,"Admin"); Assert.Equal(new DefaultAdminPermissionSeedResult(0,0),second);
        var rows = await database.Services.GetRequiredService<IPermissionRepository>().ReadOnlyListAsync();
        Assert.DoesNotContain(rows,p=>p.ProviderName=="R"&&p.Name==PermissionManagementPermissions.ManageGlobal);
    }

    public sealed class Definitions : IPermissionDefinitionProvider
    {
        public void Define(IPermissionDefinitionContext context) => context.Group("workspaceTests",group=>group.Permission("test:read"));
    }
    private sealed class WorkspaceDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly WebApplication app;
        private readonly IServiceScope scope;
        private IUnitOfWork? unit;
        private IDisposable? principal;
        public IServiceProvider Services => scope.ServiceProvider;
        public Guid ActorId { get; } = Guid.NewGuid(); public Guid OtherId { get; } = Guid.NewGuid();
        public ClaimsPrincipal Actor { get; }
        public Mock<IOrganizationScopeAccessValidator> Access { get; } = new();
        public WorkspaceDatabase(bool scoped = false, string? permissionName = null)
        {
            Actor = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,ActorId.ToString("D"))],"test"));
            var builder = WebApplication.CreateBuilder();
            builder.Configuration["ConnectionStrings:Permissions"] = "Data Source=:memory:";
            builder.Services.AddScoped(_=>new DbContextOptionsBuilder<PermissionsDbContext>().UseSqlite(connection).Options);
            builder.Services.AddRamsha(r=>r.AddPermissionsWorkspace());
            if(permissionName is not null) builder.Services.Configure<PermissionManagementOptions>(o=>{o.PermissionName=permissionName;o.GlobalOnlyPermissions.Clear();});
            if(scoped)
            {
                builder.Services.AddScoped<RoleCompanyPermissionValueResolver>(); builder.Services.AddScoped<RoleCompanyBranchPermissionValueResolver>();
                builder.Services.Configure<RamshaPermissionOptions>(o=>{o.ValueResolvers.TryAdd<RoleCompanyPermissionValueResolver>();o.ValueResolvers.TryAdd<RoleCompanyBranchPermissionValueResolver>();});
                builder.Services.AddScoped<UserCompanyPermissionValueResolver>();
                builder.Services.AddScoped<UserCompanyBranchPermissionValueResolver>();
                builder.Services.Configure<RamshaPermissionOptions>(o=>{o.ValueResolvers.TryAdd<UserCompanyPermissionValueResolver>();o.ValueResolvers.TryAdd<UserCompanyBranchPermissionValueResolver>();});
            }
            var userFinder = new Mock<IUserFinder<Guid>>();
            var roleFinder = new Mock<IRoleFinder<Guid>>();
            userFinder.Setup(x=>x.FindAsync(It.IsAny<Guid>(),It.IsAny<CancellationToken>())).ReturnsAsync((Guid id,CancellationToken _)=>new UserInfo<Guid>(id,"user",null,false));

            roleFinder.Setup(x=>x.FindByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(),It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<RoleInfo<Guid>>());
            Access.Setup(x=>x.GetAccessibleCompaniesAsync(It.IsAny<Guid>(),It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<OrganizationScopeCompanyInfo>());
            Access.Setup(x=>x.GetAccessibleBranchesAsync(It.IsAny<Guid>(),It.IsAny<Guid>(),It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<OrganizationScopeBranchInfo>());
            builder.Services.AddSingleton(userFinder.Object);
            builder.Services.AddSingleton(roleFinder.Object);
            builder.Services.Replace(ServiceDescriptor.Singleton(Access.Object));
            builder.Services.AddTransient<Definitions>(); builder.Services.Configure<RamshaPermissionOptions>(o=>o.DefinitionProviders.TryAdd<Definitions>());
            app=builder.Build(); scope=app.Services.CreateScope();
        }
        public Task Initialize()
        {
            connection.Open();
            Services.GetRequiredService<PermissionsDbContext>().Database.EnsureCreated();
            principal=Services.GetRequiredService<IPrincipalAccessor>().Change(Actor);
            unit=Services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            return Task.CompletedTask;
        }
        public async Task GrantGlobalManagement() => Assert.True((await Services.GetRequiredService<IPermissionManager>().AssignAsync(
            PermissionManagementPermissions.ManageGlobal,"U",ActorId.ToString("D"))).Succeeded);
        public async ValueTask DisposeAsync() { unit?.Dispose(); principal?.Dispose(); scope.Dispose(); await app.DisposeAsync(); await connection.DisposeAsync(); }
    }
}
