using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.Application;
using Ramsha.Organization.AspNetCore;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Identity;
using Ramsha.Security.Claims;

namespace Ramsha.Tests;

public partial class OrganizationTests
{
    [Fact]
    public async Task Ambient_scope_is_nested_idempotent_and_isolated_between_async_flows()
    {
        var current = new CurrentOrganization();
        var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        using (current.Change(company, branch))
        {
            Assert.Equal(company, current.RequireCompanyId()); Assert.Equal(branch, current.RequireBranchId());
            await Task.Run(async () =>
            {
                using (current.Change(Guid.NewGuid())) { await Task.Yield(); Assert.Null(current.BranchId); }
                Assert.Equal(company, current.CompanyId);
            });
            Assert.Equal(branch, current.BranchId);
            var nested = current.Change(null); Assert.Null(current.CompanyId);
            nested.Dispose(); nested.Dispose(); Assert.Equal(branch, current.BranchId);
        }
        Assert.Null(current.CompanyId);
        Assert.Throws<RamshaErrorException>(() => current.RequireCompanyId());
        Assert.Throws<RamshaErrorException>(() => current.Change(null, branch));
        Assert.Throws<RamshaErrorException>(() => current.Change(Guid.Empty));
    }

    [Fact]
    public async Task Defaults_fail_closed_and_never_bootstrap()
    {
        var validator = new DefaultOrganizationScopeAccessValidator(); var id = Guid.NewGuid();
        Assert.False(await validator.HasScopeAccessAsync(id, id, id));
        Assert.False(await validator.HasAllBranchesAccessAsync(id, id));
        Assert.False(await validator.HasGlobalAccessAsync(id));
        Assert.Empty(await validator.GetAccessibleCompaniesAsync(id));
        Assert.Null(await validator.GetCompanyAsync(id));
        Assert.False(await new DefaultUserFinder<Guid>().ExistsAsync(id));
        Assert.False(await new NullGlobalOrganizationAccessSeeder().EnsureGlobalAccessAsync(id));
    }

    private static ClaimsPrincipal User(Guid? id = null) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, (id ?? Guid.NewGuid()).ToString())], "test"));

    [Theory]
    [InlineData(OrganizationContextRequirement.None, false, false, 200)]
    [InlineData(OrganizationContextRequirement.Company, false, false, 400)]
    [InlineData(OrganizationContextRequirement.Branch, true, false, 400)]
    [InlineData(OrganizationContextRequirement.Company, true, false, 403)]
    [InlineData(OrganizationContextRequirement.Company, true, true, 200)]
    [InlineData(OrganizationContextRequirement.Branch, true, true, 200)]
    public async Task Middleware_validates_before_exposing_selection(OrganizationContextRequirement requirement, bool companyHeader, bool allow, int status)
    {
        var current = new CurrentOrganization(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var http = new DefaultHttpContext { User = User() }; http.Response.Body = new MemoryStream();
        http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new OrganizationContextAttribute(requirement)), "test"));
        if (companyHeader) http.Request.Headers[OrganizationContextMiddleware.CompanyHeader] = company.ToString();
        if (allow && requirement == OrganizationContextRequirement.Branch) http.Request.Headers[OrganizationContextMiddleware.BranchHeader] = branch.ToString();
        var access = new Mock<IOrganizationScopeAccessValidator>();
        access.Setup(x => x.HasAllBranchesAccessAsync(It.IsAny<Guid>(), company, It.IsAny<CancellationToken>())).ReturnsAsync(allow);
        access.Setup(x => x.HasScopeAccessAsync(It.IsAny<Guid>(), company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(allow);
        var called = false;
        await new OrganizationContextMiddleware(_ =>
        {
            called = true;
            Assert.Equal(requirement == OrganizationContextRequirement.None ? (Guid?)null : company, current.CompanyId);
            return Task.CompletedTask;
        }).InvokeAsync(http, current, access.Object);
        Assert.Equal(status, http.Response.StatusCode); Assert.Equal(status == 200, called); Assert.Null(current.CompanyId);
    }

    [Fact]
    public async Task Middleware_ignores_global_spoofing_rejects_multiple_headers_and_restores_on_exception()
    {
        var current = new CurrentOrganization(); var http = new DefaultHttpContext { User = User() };
        http.Response.Body = new MemoryStream();
        http.Request.Headers[OrganizationContextMiddleware.CompanyHeader] = "not-a-guid";
        await new OrganizationContextMiddleware(_ => { Assert.Null(current.CompanyId); return Task.CompletedTask; })
            .InvokeAsync(http, current, new DefaultOrganizationScopeAccessValidator());
        http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new OrganizationContextAttribute(OrganizationContextRequirement.Company)), "test"));
        http.Request.Headers[OrganizationContextMiddleware.CompanyHeader] = new Microsoft.Extensions.Primitives.StringValues([Guid.NewGuid().ToString(), Guid.NewGuid().ToString()]);
        await new OrganizationContextMiddleware(_ => throw new Exception("not reached")).InvokeAsync(http, current, new DefaultOrganizationScopeAccessValidator());
        Assert.Equal(400, http.Response.StatusCode);
        http.Request.Headers[OrganizationContextMiddleware.CompanyHeader] = Guid.NewGuid().ToString();
        var access = new Mock<IOrganizationScopeAccessValidator>();
        access.Setup(x => x.HasAllBranchesAccessAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new OrganizationContextMiddleware(_ => throw new InvalidOperationException())
            .InvokeAsync(http, current, access.Object));
        Assert.Null(current.CompanyId);
    }

    [Fact]
    public async Task Global_management_authorization_is_explicit_for_direct_service_callers()
    {
        var principal = new Mock<IPrincipalAccessor>(); var checker = new Mock<IPermissionChecker>();
        var authorizer = new OrganizationManagementAuthorizer(principal.Object, checker.Object);
        await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(OrganizationPermissions.Access.ManageGlobal));
        principal.SetupGet(x => x.Principal).Returns(User());
        await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(OrganizationPermissions.Access.ManageGlobal));
        checker.Setup(x => x.IsAssignedAsync(principal.Object.Principal, OrganizationPermissions.Access.ManageGlobal)).ReturnsAsync(true);
        await authorizer.AuthorizeAsync(OrganizationPermissions.Access.ManageGlobal);
        await Assert.ThrowsAsync<RamshaErrorException>(() => authorizer.AuthorizeAsync(OrganizationPermissions.Access.Manage));
    }

    [Fact]
    public async Task Scoped_roles_do_not_fall_back_to_token_roles_or_query_without_valid_scope()
    {
        var current = new CurrentOrganization(); var access = new Mock<IOrganizationScopeAccessValidator>();
        var users = new Mock<IUserFinder<Guid>>(); var roles = new Mock<IRoleFinder<Guid>>(); var assignments = new Mock<IRepository<OrganizationRoleAssignment>>(MockBehavior.Strict);
        users.Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Guid id, CancellationToken _) => new UserInfo<Guid>(id, "user"));
        var provider = new OrganizationRolePermissionKeyProvider(current, access.Object, users.Object, roles.Object, new OrganizationRoleAssignmentReader(assignments.Object));
        var user = User(); ((ClaimsIdentity)user.Identity!).AddClaim(new Claim(ClaimTypes.Role, "admin"));
        Assert.Empty(await provider.GetRoleKeysAsync(user));
        using (current.Change(Guid.NewGuid())) Assert.Empty(await provider.GetRoleKeysAsync(user));
        assignments.VerifyNoOtherCalls();
    }

    public class OwnedRow : ICompanyOwned, IBranchOwned
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid? CompanyId { get; set; }
        public Guid? BranchId { get; set; }
        public string Text { get; set; } = "value";
    }
    public class OwnedContext(DbContextOptions<OwnedContext> options) : RamshaEFDbContext<OwnedContext>(options)
    {
        public DbSet<OwnedRow> Rows => Set<OwnedRow>();
    }
    private sealed class Store : IDisposable
    {
        internal readonly CurrentOrganization Current = new();
        internal readonly ServiceProvider Services;
        internal readonly SqliteConnection Connection = new("Data Source=:memory:");
        internal readonly DbContextOptions<OwnedContext> Options;
        internal Store(bool enabled = true)
        {
            Connection.Open();
            var services = new ServiceCollection(); services.AddOptions();
            services.Configure<OrganizationDataOptions>(o => o.Enabled = enabled);
            services.AddSingleton<ICurrentOrganization>(Current);
            services.AddSingleton<IGlobalQueryFilterManager, GlobalQueryFilterManager>();
            services.AddSingleton(typeof(IGlobalQueryFilterManager<>), typeof(GlobalQueryFilterManager<>));
            services.AddSingleton<EFGlobalQueryFilterApplier<OwnedContext>>();
            Services = services.BuildServiceProvider();
            var options = Microsoft.Extensions.Options.Options.Create(new OrganizationDataOptions { Enabled = enabled });
            Options = new DbContextOptionsBuilder<OwnedContext>().UseSqlite(Connection)
                .AddInterceptors(new CompanyOwnedInterceptor(Current, options), new BranchOwnedInterceptor(Current, options)).Options;
            using var db = Open(); db.Database.EnsureCreated();
        }
        internal OwnedContext Open() => new(Options) { ServiceProvider = Services };
        public void Dispose() { Services.Dispose(); Connection.Dispose(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Writes_stamp_ownership_and_reject_cross_scope_sync_and_async(bool async)
    {
        using var store = new Store(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        using var scope = store.Current.Change(company, branch);
        using (var db = store.Open())
        {
            var row = new OwnedRow(); db.Add(row);
            if (async) await db.SaveChangesAsync(); else db.SaveChanges();
            Assert.Equal(company, row.CompanyId); Assert.Equal(branch, row.BranchId);
        }
        using (var db = store.Open())
        {
            db.Add(new OwnedRow { CompanyId = Guid.NewGuid() });
            if (async) await Assert.ThrowsAsync<RamshaErrorException>(() => db.SaveChangesAsync());
            else Assert.Throws<RamshaErrorException>(() => db.SaveChanges());
        }
        using (var db = store.Open())
        {
            var row = await db.Rows.SingleAsync(); row.BranchId = Guid.NewGuid();
            if (async) await Assert.ThrowsAsync<RamshaErrorException>(() => db.SaveChangesAsync());
            else Assert.Throws<RamshaErrorException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public async Task Cached_model_and_queries_read_current_scope_not_first_context()
    {
        using var store = new Store(); var c1 = Guid.NewGuid(); var c2 = Guid.NewGuid(); var b1 = Guid.NewGuid(); var b2 = Guid.NewGuid();
        foreach (var (c,b) in new[] { (c1,b1), (c1,b2), (c2,b1) })
            using (store.Current.Change(c,b)) { using var db = store.Open(); db.Add(new OwnedRow()); await db.SaveChangesAsync(); }
        using var first = store.Open();
        Assert.Empty(await first.Rows.ToListAsync());
        using (store.Current.Change(c1,b1)) Assert.Single(await first.Rows.ToListAsync());
        using (store.Current.Change(c1)) Assert.Equal(2, await first.Rows.CountAsync());
        using var second = store.Open(); Assert.Same(first.Model, second.Model);
        using (store.Current.Change(c2,b1)) Assert.Single(await second.Rows.ToListAsync());
        Assert.Empty(await second.Rows.ToListAsync());
    }

    [Fact]
    public async Task Isolation_is_opt_in_even_when_model_was_cached_by_enabled_application()
    {
        using (var enabled = new Store()) { using var db = enabled.Open(); Assert.Empty(await db.Rows.ToListAsync()); }
        using var store = new Store(false); using var plain = store.Open();
        plain.Add(new OwnedRow()); await plain.SaveChangesAsync();
        Assert.Single(await plain.Rows.ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Detached_forgery_cannot_update_or_delete_other_company_row(bool delete)
    {
        using var store = new Store(); var c1 = Guid.NewGuid(); var c2 = Guid.NewGuid(); var b = Guid.NewGuid(); var row = new OwnedRow();
        using (store.Current.Change(c1,b)) { using var db = store.Open(); db.Add(row); await db.SaveChangesAsync(); }
        using (store.Current.Change(c2,b))
        {
            using var db = store.Open(); var forged = new OwnedRow { Id = row.Id, CompanyId = c2, BranchId = b };
            db.Attach(forged); if (delete) db.Remove(forged); else forged.Text = "forged";
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
        }
        using (store.Current.Change(c1,b)) { using var db = store.Open(); Assert.Equal("value", (await db.Rows.SingleAsync()).Text); }
    }
}
