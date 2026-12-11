using System.Linq.Expressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Identity;
using Ramsha.Organization.Api;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Identity;
using Ramsha.Organization.Persistence;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public partial class OrganizationTests
{
    [Fact]
    public async Task Merely_loading_organization_assemblies_does_not_enable_them()
    {
        _ = typeof(OrganizationService).Assembly;
        var builder = WebApplication.CreateBuilder(); builder.Services.AddRamsha(r => r.AddIdentity());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope(); var sp = scope.ServiceProvider;
        Assert.False(sp.GetRequiredService<IOptions<OrganizationDataOptions>>().Value.Enabled);
        Assert.IsType<DefaultOrganizationScopeAccessValidator>(sp.GetRequiredService<IOrganizationScopeAccessValidator>());
        Assert.IsType<ClaimsRolePermissionKeyProvider>(sp.GetRequiredService<IRolePermissionKeyProvider>());
        Assert.Null(sp.GetService<IOrganizationService>());
        Assert.Null(sp.GetService<OrganizationService>());
        Assert.Null(sp.GetService<OrganizationAccessService>());
        Assert.Null(sp.GetService<OrganizationRoleAssignmentService>());
        Assert.Null(sp.GetService<IOrganizationRoleAssignmentService>());
        // Discovery is allowed to find the contributor, but the module must not
        // activate middleware unless Organization has actually been enabled.
        var inactivePipeline = new RamshaAppPipeline<IApplicationBuilder>();
        var inactiveContext = new Ramsha.AspNetCore.RamshaPipelineContext(inactivePipeline, sp);
        new Ramsha.Organization.AspNetCore.OrganizationPipelineContributor().Configure(inactiveContext);
        Assert.Empty(inactivePipeline.GetEntries());
        Assert.Null(await sp.GetRequiredService<IPermissionDefinitionStore>().GetPermissionAsync(OrganizationPermissions.Companies.Default));
    }

    [Fact]
    public async Task Enabling_Organization_registers_services_definitions_controllers_but_not_Identity_roles()
    {
        var builder = WebApplication.CreateBuilder(); builder.Services.AddRamsha(r => r.AddOrganization());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope(); var sp = scope.ServiceProvider;
        var pipeline = new RamshaAppPipeline<IApplicationBuilder>();
        var pipelineContext = new Ramsha.AspNetCore.RamshaPipelineContext(pipeline, sp);
        var contributors = sp.GetServices<Ramsha.AspNetCore.IRamshaPipelineContributor>().ToArray();
        Assert.Single(contributors.OfType<Ramsha.Organization.AspNetCore.OrganizationPipelineContributor>());
        foreach (var contributor in contributors) contributor.Configure(pipelineContext);
        var entries = pipeline.GetEntries().Select(x => x.Name).ToList();
        var organizationIndex = entries.IndexOf("ramsha_organization_context");
        Assert.True(organizationIndex > entries.IndexOf(Ramsha.AspNetCore.AspNetCorePipelineEntries.Routing));
        Assert.True(organizationIndex > entries.IndexOf(Ramsha.AspNetCore.AspNetCorePipelineEntries.Authentication));
        Assert.True(organizationIndex < entries.IndexOf(Ramsha.AspNetCore.AspNetCorePipelineEntries.Authorization));
        Assert.Equal(1, entries.Count(x => x == "ramsha_organization_context"));
        Assert.IsType<OrganizationService>(sp.GetRequiredService<IOrganizationService>());
        Assert.IsType<OrganizationScopeAccessValidator>(sp.GetRequiredService<IOrganizationScopeAccessValidator>());
        Assert.True(sp.GetRequiredService<IOptions<OrganizationDataOptions>>().Value.Enabled);
        Assert.IsType<ClaimsRolePermissionKeyProvider>(sp.GetRequiredService<IRolePermissionKeyProvider>());
        Assert.Null(sp.GetService<IOrganizationRoleAssignmentService>());
        var permission = await sp.GetRequiredService<IPermissionDefinitionStore>().GetPermissionAsync(OrganizationPermissions.Access.ManageGlobal);
        Assert.NotNull(permission); Assert.Equal(new[] { "U" }, permission.Providers);
        Assert.Contains(sp.GetRequiredService<ApplicationPartManager>().ApplicationParts, x => x.Name == typeof(CompaniesController).Assembly.GetName().Name);
    }

    [Fact]
    public async Task Explicit_Identity_adapter_registers_scoped_roles_and_existing_user_lookup()
    {
        var builder = WebApplication.CreateBuilder(); builder.Services.AddRamsha(r => r.AddIdentity().AddOrganizationIdentity());
        await using var app = builder.Build(); using var scope = app.Services.CreateScope(); var sp = scope.ServiceProvider;
        Assert.IsType<ClaimsRolePermissionKeyProvider>(sp.GetRequiredService<IRolePermissionKeyProvider>());
        Assert.IsType<OrganizationRolePermissionKeyProvider>(sp.GetRequiredService<IScopedRolePermissionKeyProvider>());
        Assert.Contains(typeof(ScopedRolePermissionValueResolver), sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RamshaPermissionOptions>>().Value.ValueResolvers);
        Assert.IsNotType<DefaultUserFinder<Guid>>(sp.GetRequiredService<IUserFinder<Guid>>());
        Assert.IsNotType<DefaultRoleFinder<Guid>>(sp.GetRequiredService<IRoleFinder<Guid>>());
        Assert.IsType<OrganizationRoleAssignmentService>(sp.GetRequiredService<IOrganizationRoleAssignmentService>());
    }

    [Fact]
    public async Task Direct_management_service_call_checks_permission_before_touching_data()
    {
        var authorizer = new Mock<IOrganizationManagementAuthorizer>();
        authorizer.Setup(x => x.AuthorizeAsync(OrganizationPermissions.Companies.Create, null, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden, "Denied"));
        var companies = new Mock<IRepository<Company>>(MockBehavior.Strict);
        var service = new OrganizationService(companies.Object, Mock.Of<IRepository<CompanyGroup>>(), Mock.Of<IRepository<Branch>>(),
            authorizer.Object, Mock.Of<IUnitOfWorkManager>(), new NullPermissionRevisionInvalidator());
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.CreateCompanyAsync(new("A", "Company")));
        companies.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Trusted_seeder_enlists_user_lookup_and_is_idempotent()
    {
        using var services = new ServiceCollection().AddScoped<Ramsha.UnitOfWork.UnitOfWork>()
            .AddSingleton<ICurrentUnitOfWork, Ramsha.UnitOfWork.CurrentUnitOfWork>()
            .AddScoped<IUnitOfWorkManager, Ramsha.UnitOfWork.UnitOfWorkManager>().BuildServiceProvider();
        using var scope = services.CreateScope(); var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var user = Guid.NewGuid(); var users = new Mock<IUserFinder<Guid>>();
        users.Setup(x => x.ExistsAsync(user, It.IsAny<CancellationToken>())).ReturnsAsync(() => work.Current is not null);
        var rows = new List<GlobalOrganizationAccess>(); var repository = ReadRepository(rows);
        repository.Setup(x => x.AddAsync(It.IsAny<GlobalOrganizationAccess>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((GlobalOrganizationAccess row, bool _, CancellationToken __) => { rows.Add(row); return row; });
        var revisions = new Mock<IPermissionRevisionInvalidator>();
        var seeder = new GlobalOrganizationAccessSeeder(repository.Object, users.Object, work, revisions.Object);
        Assert.True(await seeder.EnsureGlobalAccessAsync(user));
        Assert.False(await seeder.EnsureGlobalAccessAsync(user)); Assert.Single(rows);
        revisions.Verify(x => x.BumpUserAsync(user, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task App_organization_context_replaces_built_in_context_for_all_organization_repositories()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:Organization"] = "Data Source=:memory:";
        builder.Services.AddRamsha(r => r.AddOrganization());
        builder.Services.AddScoped(_ => new DbContextOptionsBuilder<ReplacementOrganizationContext>()
            .UseSqlite("Data Source=:memory:").Options);
        builder.Services.AddRamshaDbContext<ReplacementOrganizationContext>(options =>
        {
            options.AddDefaultRepositories(includeAllEntities: true);
            options.ReplaceDbContext<IOrganizationDbContext>();
        });
        await using var app = builder.Build();
        using var scope = app.Services.CreateScope(); var services = scope.ServiceProvider;
        var work = services.GetRequiredService<IUnitOfWorkManager>();
        using var unit = work.Begin(new UnitOfWorkOptions());
        var context = await services.GetRequiredService<IDbContextProvider<IOrganizationDbContext>>().GetDbContextAsync();
        Assert.IsType<ReplacementOrganizationContext>(context);
        var db = (ReplacementOrganizationContext)context;
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        // A concrete OrganizationDbContext-backed repository would fail here: no
        // provider is configured for it. Every module repository must share db.
        Assert.Equal(0, await services.GetRequiredService<IRepository<Company>>().CountAsync());
        Assert.Equal(0, await services.GetRequiredService<IRepository<Branch>>().CountAsync());
        Assert.Equal(0, await services.GetRequiredService<IRepository<CompanyGroup>>().CountAsync());
        Assert.Equal(0, await services.GetRequiredService<IRepository<GlobalOrganizationAccess>>().CountAsync());
        Assert.Equal(0, await services.GetRequiredService<IRepository<UserCompanyAccess>>().CountAsync());
        Assert.Equal(0, await services.GetRequiredService<IRepository<UserBranchAccess>>().CountAsync());
        Assert.Equal(0, await services.GetRequiredService<IRepository<OrganizationRoleAssignment>>().CountAsync());
        Assert.Equal(0, await services.GetRequiredService<IRepository<Company, Guid>>().CountAsync());
        await unit.CompleteAsync();
    }

    [ConnectionString("Organization")]
    public sealed class ReplacementOrganizationContext(DbContextOptions<ReplacementOrganizationContext> options)
        : RamshaEFDbContext<ReplacementOrganizationContext>(options), IOrganizationDbContext
    {
        public DbSet<Company> Companies => Set<Company>();
        public DbSet<Branch> Branches => Set<Branch>();
        public DbSet<CompanyGroup> CompanyGroups => Set<CompanyGroup>();
        public DbSet<GlobalOrganizationAccess> GlobalOrganizationAccesses => Set<GlobalOrganizationAccess>();
        public DbSet<UserCompanyAccess> UserCompanyAccesses => Set<UserCompanyAccess>();
        public DbSet<UserBranchAccess> UserBranchAccesses => Set<UserBranchAccess>();
        public DbSet<OrganizationRoleAssignment> OrganizationRoleAssignments => Set<OrganizationRoleAssignment>();
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.ConfigureOrganization();
            base.OnModelCreating(builder);
        }
    }

    // Live in-memory query doubles honor the actual repository predicates and
    // reflect changes immediately, unlike canned positive membership responses.
    private static Mock<IRepository<T>> ReadRepository<T>(List<T> rows) where T : class, IEntity
    {
        var repository = new Mock<IRepository<T>>();
        repository.Setup(x => x.AnyAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<T, bool>> predicate, CancellationToken _) => Task.FromResult(rows.Any(predicate.Compile())));
        repository.Setup(x => x.ReadOnlyAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<IEnumerable<Expression<Func<T, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<T, bool>> predicate, IEnumerable<Expression<Func<T, object>>>? _, CancellationToken __) => Task.FromResult(rows.FirstOrDefault(predicate.Compile())));
        repository.Setup(x => x.ReadOnlyListAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<IEnumerable<Expression<Func<T, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<T, bool>> predicate, IEnumerable<Expression<Func<T, object>>>? _, CancellationToken __) => Task.FromResult<IReadOnlyList<T>>(rows.Where(predicate.Compile()).ToArray()));
        return repository;
    }

    [Fact]
    public async Task Live_membership_distinguishes_company_membership_from_all_branches_and_revocation()
    {
        var user = Guid.NewGuid(); var company = new Company("a", "A"); var other = new Company("b", "B");
        var branch = new Branch(company.Id, "1", "One"); var second = new Branch(company.Id, "2", "Two"); var foreign = new Branch(other.Id, "3", "Three");
        var members = new List<UserCompanyAccess> { new(user, company.Id, BranchAccessMode.SelectedBranches) };
        var branches = new List<UserBranchAccess> { new(user, company.Id, branch.Id) }; var global = new List<GlobalOrganizationAccess>();
        var access = new OrganizationScopeAccessValidator(ReadRepository(new List<Company> { company, other }).Object,
            ReadRepository(new List<Branch> { branch, second, foreign }).Object, ReadRepository(global).Object,
            ReadRepository(members).Object, ReadRepository(branches).Object);
        Assert.True(await access.HasScopeAccessAsync(user, company.Id, null));
        Assert.False(await access.HasAllBranchesAccessAsync(user, company.Id));
        Assert.True(await access.HasScopeAccessAsync(user, company.Id, branch.Id));
        Assert.False(await access.HasScopeAccessAsync(user, company.Id, second.Id));
        Assert.False(await access.HasScopeAccessAsync(user, company.Id, foreign.Id));
        Assert.Single(await access.GetAccessibleCompaniesAsync(user)); Assert.Single(await access.GetAccessibleBranchesAsync(user, company.Id));
        branches.Clear(); Assert.False(await access.HasScopeAccessAsync(user, company.Id, branch.Id));
        members[0].ChangeBranchAccessMode(BranchAccessMode.AllBranches);
        Assert.True(await access.HasAllBranchesAccessAsync(user, company.Id)); Assert.Equal(2, (await access.GetAccessibleBranchesAsync(user, company.Id)).Count);
        members.Clear(); Assert.False(await access.HasAllBranchesAccessAsync(user, company.Id));
        global.Add(new(user)); Assert.True(await access.HasAllBranchesAccessAsync(user, company.Id));
        branch.SetActive(false); Assert.False(await access.HasScopeAccessAsync(user, company.Id, branch.Id));
        company.SetActive(false); Assert.False(await access.HasScopeAccessAsync(user, company.Id, second.Id));
    }

    [Fact]
    public async Task Scoped_role_keys_are_live_names_and_exact_scope_with_expiry_and_lockout()
    {
        var current = new CurrentOrganization(); var company = Guid.NewGuid(); var branch = Guid.NewGuid(); var userId = Guid.NewGuid();
        var companyRole = Guid.NewGuid(); var branchRole = Guid.NewGuid(); var otherRole = Guid.NewGuid();
        var rows = new List<OrganizationRoleAssignment>
        {
            new(userId, companyRole, company), new(userId, branchRole, company, branch),
            new(userId, otherRole, company, Guid.NewGuid()),
            new(userId, Guid.NewGuid(), company, null, DateTimeOffset.UtcNow.AddDays(-1)),
            new(userId, Guid.NewGuid(), Guid.NewGuid())
        };
        var users = new Mock<IUserFinder<Guid>>(); var roles = new Mock<IRoleFinder<Guid>>(); var access = new Mock<IOrganizationScopeAccessValidator>();
        users.Setup(x => x.FindAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(new UserInfo<Guid>(userId, "user"));
        var name = "Manager";
        roles.Setup(x => x.FindAsync(companyRole, It.IsAny<CancellationToken>())).ReturnsAsync(() => new RoleInfo<Guid>(companyRole, name));
        roles.Setup(x => x.FindAsync(branchRole, It.IsAny<CancellationToken>())).ReturnsAsync(new RoleInfo<Guid>(branchRole, "Clerk"));
        access.Setup(x => x.HasScopeAccessAsync(userId, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        access.Setup(x => x.HasAllBranchesAccessAsync(userId, company, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var provider = new OrganizationRolePermissionKeyProvider(current, access.Object, users.Object, roles.Object, new OrganizationRoleAssignmentReader(ReadRepository(rows).Object));
        var user = User(userId);
        using (current.Change(company)) Assert.Equal(new[] { "Manager" }, await provider.GetRoleKeysAsync(user));
        using (current.Change(company,branch))
        {
            Assert.Equal(new[] { "Clerk", "Manager" }, (await provider.GetRoleKeysAsync(user)).OrderBy(x => x));
            name = "Renamed"; Assert.Contains("Renamed", await provider.GetRoleKeysAsync(user));
            rows[1].Update(false, null); Assert.Equal(new[] { "Renamed" }, await provider.GetRoleKeysAsync(user));
            roles.Setup(x => x.FindAsync(companyRole, It.IsAny<CancellationToken>())).ReturnsAsync((RoleInfo<Guid>?)null);
            Assert.Empty(await provider.GetRoleKeysAsync(user));
            users.Setup(x => x.FindAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync((UserInfo<Guid>?)null);
            Assert.Empty(await provider.GetRoleKeysAsync(user));
        }
    }

    private sealed class MutationProbe(IUnitOfWorkManager work, IPermissionRevisionInvalidator revisions)
        : OrganizationApplicationServiceBase(Mock.Of<IOrganizationManagementAuthorizer>(), work, revisions)
    {
        public Task<bool> Run(Guid user, bool fail = false) => Mutate(() => fail
            ? Task.FromException<bool>(new InvalidOperationException("mutation failed")) : Task.FromResult(true), CancellationToken.None, user);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Revisions_wait_for_real_completion_and_never_run_on_failure_or_rollback(bool fail, bool rollback)
    {
        using var services = new ServiceCollection().AddScoped<Ramsha.UnitOfWork.UnitOfWork>()
            .AddSingleton<ICurrentUnitOfWork, Ramsha.UnitOfWork.CurrentUnitOfWork>()
            .AddScoped<IUnitOfWorkManager, Ramsha.UnitOfWork.UnitOfWorkManager>().BuildServiceProvider();
        using var scope = services.CreateScope(); var work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var revision = new Mock<IPermissionRevisionInvalidator>();
        using var parent = work.Begin(new UnitOfWorkOptions { IsTransactional = true });
        var probe = new MutationProbe(work, revision.Object); var user = Guid.NewGuid();
        if (fail) await Assert.ThrowsAsync<InvalidOperationException>(() => probe.Run(user, true)); else await probe.Run(user);
        revision.Verify(x => x.BumpUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        if (rollback) await parent.RollbackAsync();
        await parent.CompleteAsync();
        Assert.Equal(!fail && !rollback, parent.IsCompleted);
        revision.Verify(x => x.BumpUserAsync(user, CancellationToken.None), fail || rollback ? Times.Never : Times.Once);
    }

    [Fact]
    public async Task Organization_model_enforces_branch_company_and_portable_expiry_queries()
    {
        using var store = new Store(false);
        var services = new ServiceCollection().AddOptions();
        services.AddSingleton<EFGlobalQueryFilterApplier<OrganizationDbContext>>();
        using var provider = services.BuildServiceProvider();
        var options = new DbContextOptionsBuilder<OrganizationDbContext>().UseSqlite(store.Connection).Options;
        using var db = new OrganizationDbContext(options) { ServiceProvider = provider };
        // OwnedContext used a different model on this connection; recreate its tables.
        await db.Database.EnsureDeletedAsync(); await db.Database.EnsureCreatedAsync();
        var company = new Company("a", "A"); var other = new Company("b", "B"); var branch = new Branch(company.Id, "1", "One");
        db.AddRange(company, other, branch); await db.SaveChangesAsync();
        var user = Guid.NewGuid(); var role = Guid.NewGuid();
        db.Add(new OrganizationRoleAssignment(user, role, company.Id, branch.Id, DateTimeOffset.UtcNow.AddDays(1))); await db.SaveChangesAsync();
        var now = DateTimeOffset.UtcNow;
        Assert.Single(await db.OrganizationRoleAssignments.Where(x => x.ExpiresAtUtc > now).ToListAsync());
        db.Add(new UserCompanyAccess(user, other.Id, BranchAccessMode.SelectedBranches)); await db.SaveChangesAsync();
        db.Add(new UserBranchAccess(user, other.Id, branch.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
