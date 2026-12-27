using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.Common.Domain;
using Ramsha.Identity.Api;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.UnitOfWork.Abstractions;
using IdentityContext = Ramsha.Identity.Persistence.IdentityDbContext<Ramsha.Identity.Domain.RamshaIdentityUser, Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid, Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserLogin<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserToken<System.Guid>>;

namespace Ramsha.Tests;

public partial class IdentityRoleFlagsTests
{
    [Fact]
    public async Task System_role_survives_reload_and_rejects_manager_and_http_rename_delete_but_allows_default_changes()
    {
        await using var host = await Host.Create();
        var id = await host.SeedRole("SystemReader", isDefault: false, system: true);
        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var manager = services.GetRequiredService<RoleManager<RamshaIdentityRole>>();
            var role = (await manager.FindByIdAsync(id.ToString()))!;
            Assert.True(role.IsSystem); Assert.False(role.IsDefault);
            var found = await services.GetRequiredService<IRoleFinder<Guid>>().FindAsync(id);
            Assert.True(found!.IsSystem); Assert.False(found.IsDefault);
            Assert.Throws<RamshaErrorException>(() => role.Name = "EntityBypass");
            Assert.False((await manager.SetRoleNameAsync(role, "ManagerBypass")).Succeeded);
            Assert.False((await manager.DeleteAsync(role)).Succeeded);
            Assert.True((await manager.SetRoleNameAsync(role, role.Name)).Succeeded);
        }
        using var client = host.Admin();
        Assert.False((await client.PutAsJsonAsync($"/api/roles/{id}", new { name = "HttpBypass", isDefault = true })).IsSuccessStatusCode);
        Assert.False((await client.DeleteAsync($"/api/roles/{id}")).IsSuccessStatusCode);
        Assert.True((await client.PutAsJsonAsync($"/api/roles/{id}", new { name = "SystemReader", isDefault = true, isSystem = false })).IsSuccessStatusCode);
        var read = (await client.GetFromJsonAsync<RamshaIdentityRoleDto>($"/api/roles/{id}"))!;
        Assert.Equal("SystemReader", read.Name); Assert.True(read.IsSystem); Assert.True(read.IsDefault);
        var list = await client.GetFromJsonAsync<List<RamshaIdentityRoleDto>>("/api/roles");
        Assert.Contains(list!, x => x.Id == id.ToString() && x.IsSystem && x.IsDefault);
        using var response = await client.GetAsync($"/api/roles/{id}");
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("isBase", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Default_roles_apply_only_to_new_users_and_system_ownership_is_not_client_writable()
    {
        await using var host = await Host.Create(); using var client = host.Admin();
        var existing = await host.CreateUser(client, "existing");
        var role = await host.SeedRole("Everyone", isDefault: true, system: true);
        var fresh = await host.CreateUser(client, "fresh");
        Assert.Empty((await client.GetFromJsonAsync<List<string>>($"/api/users/{existing}/roles"))!);
        Assert.Contains("Everyone", (await client.GetFromJsonAsync<List<string>>($"/api/users/{fresh}/roles"))!);
        // Omitting IsDefault during an ordinary rename/update must preserve the current flag.
        Assert.True((await client.PutAsJsonAsync($"/api/roles/{role}", new { name = "Everyone" })).IsSuccessStatusCode);
        Assert.True((await client.GetFromJsonAsync<RamshaIdentityRoleDto>($"/api/roles/{role}"))!.IsDefault);
        Assert.True((await client.PutAsJsonAsync($"/api/roles/{role}", new { name = "Everyone", isDefault = false })).IsSuccessStatusCode);
        var later = await host.CreateUser(client, "later");
        Assert.Empty((await client.GetFromJsonAsync<List<string>>($"/api/users/{later}/roles"))!);
        Assert.Contains("Everyone", (await client.GetFromJsonAsync<List<string>>($"/api/users/{fresh}/roles"))!);
        Assert.True((await client.PostAsJsonAsync("/api/roles", new { name = "ClientRole", isDefault = false, isSystem = true })).IsSuccessStatusCode);
        var roles = (await client.GetFromJsonAsync<List<RamshaIdentityRoleDto>>("/api/roles"))!;
        var clientRole = Assert.Single(roles, r => r.Name == "ClientRole"); Assert.False(clientRole.IsSystem);
        Assert.True((await client.PutAsJsonAsync($"/api/roles/{clientRole.Id}", new { name = "Renamed", isDefault = true })).IsSuccessStatusCode);
        Assert.True((await client.DeleteAsync($"/api/roles/{clientRole.Id}")).IsSuccessStatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Identity_management_requires_explicit_host_authorization(bool defaultPolicy)
    {
        await using var host = await Host.Create(configurePolicy: !defaultPolicy);
        using var anonymous = host.App.GetTestClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/roles")).StatusCode);
        using var ordinary = host.App.GetTestClient(); ordinary.DefaultRequestHeaders.Add("Test-User", "ordinary");
        Assert.Equal(HttpStatusCode.Forbidden, (await ordinary.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ordinary.PostAsJsonAsync("/api/roles", new { name = "Escalation" })).StatusCode);
        using var admin = host.Admin();
        Assert.Equal(defaultPolicy ? HttpStatusCode.Forbidden : HttpStatusCode.OK, (await admin.GetAsync("/api/roles")).StatusCode);
    }

    [Fact]
    public async Task User_management_uses_validated_json_bodies_and_invalid_password_replacement_retains_old_password()
    {
        await using var host = await Host.Create(); using var client = host.Admin();
        var id = await host.CreateUser(client, "passwordUser");
        var route = $"/api/users/{id}";
        Assert.False((await client.PostAsync(route + "/password/set?password=Leaked-Pass123!", null)).IsSuccessStatusCode);
        Assert.False((await client.PostAsJsonAsync(route + "/password/set", new { })).IsSuccessStatusCode);
        Assert.False((await client.PostAsJsonAsync(route + "/password/set", new { password = "x" })).IsSuccessStatusCode);
        await host.CheckPassword(id, "Valid-Pass123!");
        Assert.True((await client.PostAsJsonAsync(route + "/password/set", new { password = "Replacement-Pass123!" })).IsSuccessStatusCode);
        await host.CheckPassword(id, "Replacement-Pass123!");
        Assert.True((await client.PostAsJsonAsync(route + "/password/change", new { oldPassword = "Replacement-Pass123!", newPassword = "Changed-Pass123!" })).IsSuccessStatusCode);
        await host.CheckPassword(id, "Changed-Pass123!");
        Assert.False((await client.PostAsJsonAsync(route + "/email/set", new { email = "invalid" })).IsSuccessStatusCode);
        Assert.True((await client.PostAsJsonAsync(route + "/email/set", new { email = "changed@example.test" })).IsSuccessStatusCode);
        Assert.True((await client.PostAsJsonAsync(route + "/username/set", new { userName = "changedUser" })).IsSuccessStatusCode);
        Assert.True((await client.PostAsJsonAsync(route + "/lockout", new { end = DateTimeOffset.UtcNow.AddDays(1) })).IsSuccessStatusCode);
        var user = (await client.GetFromJsonAsync<RamshaIdentityUserDto>(route))!;
        Assert.Equal("changedUser", user.UserName); Assert.Equal("changed@example.test", user.Email); Assert.NotNull(user.LockoutEnd);
        Assert.True((await client.PostAsync(route + "/unlock", null)).IsSuccessStatusCode);
        Assert.Null((await client.GetFromJsonAsync<RamshaIdentityUserDto>(route))!.LockoutEnd);
    }

    [Fact]
    public async Task User_create_cannot_bypass_role_management_permission_and_denial_creates_no_user()
    {
        await using var host = await Host.Create(allowRoleAssignment: false);
        await host.SeedRole("Privileged", isDefault: false, system: false);
        await host.SeedRole("DefaultReader", isDefault: true, system: false);
        using var client = host.Admin();
        using var denied = await client.PostAsJsonAsync("/api/users", new
        {
            username = "RoleEscalation", password = "Valid-Pass123!", email = "escalation@example.test", roles = new[] { "Privileged" }
        });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.DoesNotContain((await client.GetFromJsonAsync<List<RamshaIdentityUserDto>>("/api/users"))!, u => u.UserName == "RoleEscalation");
        var id = await host.CreateUser(client, "OrdinaryCreate");
        Assert.Equal(new[] { "DefaultReader" }, await client.GetFromJsonAsync<List<string>>($"/api/users/{id}/roles"));
        using var setRoles = await client.PutAsJsonAsync($"/api/users/{id}/roles", new[] { "Privileged" });
        Assert.Equal(HttpStatusCode.Forbidden, setRoles.StatusCode);
    }

    [Fact]
    public async Task User_create_with_role_management_permission_still_accepts_explicit_roles()
    {
        await using var host = await Host.Create();
        await host.SeedRole("ExplicitReader", isDefault: false, system: false);
        using var client = host.Admin();
        using var response = await client.PostAsJsonAsync("/api/users", new
        { username = "AssignedAtCreate", password = "Valid-Pass123!", roles = new[] { "ExplicitReader" } });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var user = Assert.Single((await client.GetFromJsonAsync<List<RamshaIdentityUserDto>>("/api/users"))!, u => u.UserName == "AssignedAtCreate");
        Assert.Contains("ExplicitReader", (await client.GetFromJsonAsync<List<string>>($"/api/users/{user.Id}/roles"))!);
    }

    [Fact]
    public async Task User_created_event_is_raised_once_on_successful_create_not_on_update_or_delete()
    {
        await using var host = await Host.Create();
        using var scope = host.App.Services.CreateScope(); var services = scope.ServiceProvider;
        using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
        var manager = services.GetRequiredService<UserManager<RamshaIdentityUser>>();
        var user = new RamshaIdentityUser { Id = Guid.NewGuid(), UserName = "EventUser" };
        Assert.True((await manager.CreateAsync(user, "Valid-Pass123!")).Succeeded);
        Assert.Single(user.GetEvents().Where(e => e.Data is IdentityUserCreatedDomainEvent<RamshaIdentityUser>));
        user.ClearEvents(); user.PhoneNumber = "12345";
        Assert.True((await manager.UpdateAsync(user)).Succeeded);
        Assert.DoesNotContain(user.GetEvents(), e => e.Data is IdentityUserCreatedDomainEvent<RamshaIdentityUser>);
        Assert.True((await manager.DeleteAsync(user)).Succeeded);
        Assert.DoesNotContain(user.GetEvents(), e => e.Data is IdentityUserCreatedDomainEvent<RamshaIdentityUser>);
        var invalid = new RamshaIdentityUser { Id = Guid.NewGuid(), UserName = "FailedCreate" };
        Assert.False((await manager.CreateAsync(invalid, "x")).Succeeded);
        Assert.Empty(invalid.GetEvents());
    }

    [Fact]
    public async Task Identity_tokens_and_claim_lookup_persist_across_scopes()
    {
        await using var host = await Host.Create();
        using var client = host.Admin();
        var id = await host.CreateUser(client, "tokenUser");
        var claim = new Claim("permission", "read");

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var manager = services.GetRequiredService<UserManager<RamshaIdentityUser>>();
            var user = (await manager.FindByIdAsync(id))!;
            Assert.True((await manager.SetAuthenticationTokenAsync(user, "Provider", "access", "first")).Succeeded);
            Assert.True((await manager.AddClaimAsync(user, claim)).Succeeded);
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var manager = services.GetRequiredService<UserManager<RamshaIdentityUser>>();
            var user = (await manager.FindByIdAsync(id))!;
            Assert.Equal("first", await manager.GetAuthenticationTokenAsync(user, "Provider", "access"));
            Assert.True((await manager.SetAuthenticationTokenAsync(user, "Provider", "access", "second")).Succeeded);
            Assert.Contains(await manager.GetUsersForClaimAsync(claim), found => found.Id.ToString() == id);
            Assert.Empty(await manager.GetUsersForClaimAsync(new Claim("permission", "write")));
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var manager = services.GetRequiredService<UserManager<RamshaIdentityUser>>();
            var user = (await manager.FindByIdAsync(id))!;
            Assert.Equal("second", await manager.GetAuthenticationTokenAsync(user, "Provider", "access"));
            Assert.True((await manager.RemoveAuthenticationTokenAsync(user, "Provider", "access")).Succeeded);
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<RamshaIdentityUser>>();
            var user = (await manager.FindByIdAsync(id))!;
            Assert.Null(await manager.GetAuthenticationTokenAsync(user, "Provider", "access"));
        }
    }

    [Fact]
    public async Task Role_store_persists_tracked_and_detached_claims_and_preserves_system_ownership()
    {
        await using var host = await Host.Create();
        var id = await host.SeedRole("RoleClaims", isDefault: false, system: false);
        var read = new Claim("permission", "read");
        var write = new Claim("permission", "write");

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var manager = services.GetRequiredService<RoleManager<RamshaIdentityRole>>();
            var role = (await manager.FindByIdAsync(id.ToString()))!;
            Assert.True((await manager.AddClaimAsync(role, read)).Succeeded);
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var db = services.GetRequiredService<IdentityContext>();
            var role = await db.Roles.AsNoTracking().Include(x => x.Claims).SingleAsync(x => x.Id == id);
            Assert.Contains(role.Claims, claim => claim.ClaimType == read.Type && claim.ClaimValue == read.Value);
            role.Name = "RenamedRole";
            role.NormalizedName = "RENAMEDROLE";
            role.RemoveClaim(read);
            role.AddClaim(write);
            await services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole, Guid>>().UpdateAsync(role);
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
            var role = await db.Roles.AsNoTracking().Include(x => x.Claims).SingleAsync(x => x.Id == id);
            Assert.Equal("RenamedRole", role.Name);
            Assert.Equal("RENAMEDROLE", role.NormalizedName);
            Assert.Equal(write.Value, Assert.Single(role.Claims).ClaimValue);
        }

        var systemId = await host.SeedRole("SystemClaims", isDefault: false, system: true);
        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var repository = services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole, Guid>>();
            var detached = new RamshaIdentityRole(systemId, "SystemClaims") { IsDefault = true };
            await repository.UpdateAsync(detached);
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var db = services.GetRequiredService<IdentityContext>();
            var role = await db.Roles.AsNoTracking().SingleAsync(x => x.Id == systemId);
            Assert.True(role.IsSystem);
            Assert.True(role.IsDefault);
            var detached = new RamshaIdentityRole(systemId, "Bypass");
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                services.GetRequiredService<IIdentityRoleRepository<RamshaIdentityRole, Guid>>().UpdateAsync(detached));
        }
    }

    [Fact]
    public async Task Detached_identity_aggregate_updates_reconcile_tokens_and_claims()
    {
        await using var host = await Host.Create();
        using var client = host.Admin();
        var id = Guid.Parse(await host.CreateUser(client, "detachedTokens"));
        var claim = new Claim("detached", "value");

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var db = services.GetRequiredService<IdentityContext>();
            var user = await db.Users.AsNoTracking().Include(x => x.Claims).Include(x => x.Roles)
                .Include(x => x.Logins).Include(x => x.Tokens).SingleAsync(x => x.Id == id);
            user.AddToken("provider", "access", "first");
            user.AddClaim(claim);
            await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().UpdateAsync(user);
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var db = services.GetRequiredService<IdentityContext>();
            var user = await db.Users.AsNoTracking().Include(x => x.Claims).Include(x => x.Roles)
                .Include(x => x.Logins).Include(x => x.Tokens).SingleAsync(x => x.Id == id);
            Assert.Equal("first", user.FindToken("provider", "access")?.Value);
            Assert.True(user.HasClaim(claim));
            user.AddToken("provider", "access", "second");
            user.RemoveClaim(claim);
            await services.GetRequiredService<IIdentityUserRepository<RamshaIdentityUser, Guid>>().UpdateAsync(user);
            await unit.CompleteAsync();
        }

        using (var scope = host.App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
            var user = await db.Users.AsNoTracking().Include(x => x.Claims).Include(x => x.Tokens).SingleAsync(x => x.Id == id);
            Assert.Equal("second", user.FindToken("provider", "access")?.Value);
            Assert.False(user.HasClaim(claim));
        }
    }

    private sealed class Host(WebApplication app, SqliteConnection connection) : IAsyncDisposable
    {
        public WebApplication App => app;
        public static async Task<Host> Create(bool configurePolicy = true, bool allowRoleAssignment = true, Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor? interceptor = null)
        {
            var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
            var builder = WebApplication.CreateBuilder(); builder.WebHost.UseTestServer();
            builder.Configuration["ConnectionStrings:Default"] = "Data Source=:memory:";
            builder.Services.AddScoped(_ =>
            {
                var options = new DbContextOptionsBuilder<IdentityContext>().UseSqlite(connection);
                if (interceptor is not null) options.AddInterceptors(interceptor);
                return options.Options;
            });
            builder.Services.AddRamsha(r => r.AddIdentity());
            builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuth>("test", _ => { });
            if (configurePolicy) builder.Services.AddAuthorization(o =>
            {
                ModulePermissionTestPolicies.Identity(o);
                if (!allowRoleAssignment) o.AddPolicy(Ramsha.Identity.Shared.IdentityPermissions.Users.ManageRoles,
                    p => p.RequireAuthenticatedUser().RequireAssertion(_ => false));
            });
            var app = builder.Build(); app.UseAuthentication(); app.UseAuthorization(); app.MapControllers();
            using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<IdentityContext>().Database.EnsureCreatedAsync();
            await app.StartAsync(); return new(app, connection);
        }
        public HttpClient Admin()
        {
            var client = app.GetTestClient(); client.DefaultRequestHeaders.Add("Test-User", "admin"); return client;
        }
        public async Task<Guid> SeedRole(string name, bool isDefault, bool system)
        {
            using var scope = app.Services.CreateScope(); var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var role = new RamshaIdentityRole(Guid.NewGuid(), name) { IsDefault = isDefault }; if (system) role.MarkAsSystem();
            var result = await services.GetRequiredService<RoleManager<RamshaIdentityRole>>().CreateAsync(role);
            Assert.True(result.Succeeded, string.Join(";", result.Errors.Select(e => e.Description)));
            await unit.CompleteAsync(); return role.Id;
        }
        public async Task<string> CreateUser(HttpClient client, string name)
        {
            using var response = await client.PostAsJsonAsync("/api/users", new { username = name, password = "Valid-Pass123!", email = name + "@example.test" });
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            var users = (await client.GetFromJsonAsync<List<RamshaIdentityUserDto>>("/api/users"))!;
            return Assert.Single(users, u => u.UserName == name).Id;
        }
        public async Task CheckPassword(string id, string password)
        {
            using var scope = app.Services.CreateScope(); var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var manager = services.GetRequiredService<UserManager<RamshaIdentityUser>>();
            Assert.True(await manager.CheckPasswordAsync((await manager.FindByIdAsync(id))!, password));
        }
        public async ValueTask DisposeAsync() { await app.DisposeAsync(); await connection.DisposeAsync(); }
    }
    private sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var user = Request.Headers["Test-User"].ToString();
            if (user.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user) };
            if (user == "admin") claims.Add(new("identity-admin", "true"));
            return Task.FromResult(AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name)));
        }
    }
}
