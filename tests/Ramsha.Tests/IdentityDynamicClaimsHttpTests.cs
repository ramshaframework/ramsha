using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Ramsha.Authorization;
using Ramsha.Identity.Domain;
using Ramsha.Security.Claims;
using Ramsha.UnitOfWork.Abstractions;
using IdentityContext = Ramsha.Identity.Persistence.IdentityDbContext<Ramsha.Identity.Domain.RamshaIdentityUser, Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid, Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserLogin<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserToken<System.Guid>>;

namespace Ramsha.Tests;

public class IdentityDynamicClaimsHttpTests
{
    [Theory]
    [InlineData("dynamic-jwt")]
    [InlineData("dynamic-cookie")]
    public async Task Same_credential_observes_committed_role_addition_removal_and_rename_on_next_request(string scheme)
    {
        await using var host = await Host.Create(); using var client = await host.Client(scheme);
        // The credential contains TokenOld; the live user initially has no roles.
        Assert.Empty((await client.GetFromJsonAsync<string[]>($"/{scheme}/roles"))!);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/{scheme}/admin")).StatusCode);
        Assert.False(await client.GetFromJsonAsync<bool>($"/{scheme}/permission"));
        await host.Mutate(db => { db.UserRoles.Add(new(host.UserId, host.RoleId)); return Task.CompletedTask; });
        Assert.Equal(new[] { "Admin" }, await client.GetFromJsonAsync<string[]>($"/{scheme}/roles"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/{scheme}/admin")).StatusCode);
        Assert.True(await client.GetFromJsonAsync<bool>($"/{scheme}/permission"));
        await host.Mutate(async db => { var role = await db.Roles.SingleAsync(); role.Name = "Renamed"; role.NormalizedName = "RENAMED"; });
        Assert.Equal(new[] { "Renamed" }, await client.GetFromJsonAsync<string[]>($"/{scheme}/roles"));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/{scheme}/admin")).StatusCode);
        await host.Mutate(async db => db.UserRoles.RemoveRange(await db.UserRoles.ToArrayAsync()));
        Assert.Empty((await client.GetFromJsonAsync<string[]>($"/{scheme}/roles"))!);
    }

    [Theory]
    [InlineData("dynamic-jwt")]
    [InlineData("dynamic-cookie")]
    public async Task Authentication_and_repeated_transformations_use_one_membership_query_per_request(string scheme)
    {
        await using var host = await Host.Create(); using var client = await host.Client(scheme);
        await host.Mutate(db => { db.UserRoles.Add(new(host.UserId, host.RoleId)); return Task.CompletedTask; });
        host.Counter.Commands.Clear();
        Assert.Equal(new[] { "Admin" }, await client.GetFromJsonAsync<string[]>($"/{scheme}/roles"));
        Assert.Single(host.Counter.Commands.Where(x => x.Contains("RamshaIdentityUsers", StringComparison.Ordinal) && x.Contains("JOIN", StringComparison.OrdinalIgnoreCase)));
        host.Counter.Commands.Clear();
        Assert.Equal(new[] { "Admin" }, await client.GetFromJsonAsync<string[]>($"/{scheme}/roles"));
        Assert.Single(host.Counter.Commands.Where(x => x.Contains("RamshaIdentityUsers", StringComparison.Ordinal) && x.Contains("JOIN", StringComparison.OrdinalIgnoreCase)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Lockout_and_user_deletion_remove_role_authority_without_claim_fallback(bool delete)
    {
        await using var host = await Host.Create(); using var client = await host.Client("dynamic-jwt");
        await host.Mutate(db => { db.UserRoles.Add(new(host.UserId, host.RoleId)); return Task.CompletedTask; });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/dynamic-jwt/admin")).StatusCode);
        await host.Mutate(async db =>
        {
            var user = await db.Users.SingleAsync();
            if (delete) db.Users.Remove(user);
            else { user.LockoutEnabled = true; user.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); }
        });
        Assert.Empty((await client.GetFromJsonAsync<string[]>("/dynamic-jwt/roles"))!);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/dynamic-jwt/admin")).StatusCode);
    }

    [Fact]
    public async Task Shared_reader_also_supports_trusted_non_http_calls_and_scope_pinning()
    {
        await using var host = await Host.Create();
        using var oldScope = host.App.Services.CreateScope();
        var reader = oldScope.ServiceProvider.GetRequiredService<IIdentityRoleMembershipReader<Guid>>();
        Assert.True((await reader.ReadAsync(host.UserId)).Exists);
        Assert.Empty((await reader.ReadAsync(host.UserId)).Roles);
        await host.Mutate(db => { db.UserRoles.Add(new(host.UserId, host.RoleId)); return Task.CompletedTask; });
        Assert.Empty((await reader.ReadAsync(host.UserId)).Roles);
        using var nextScope = host.App.Services.CreateScope();
        Assert.Equal(new[] { "Admin" }, (await nextScope.ServiceProvider.GetRequiredService<IIdentityRoleMembershipReader<Guid>>().ReadAsync(host.UserId)).Roles);
        var claims = await nextScope.ServiceProvider.GetRequiredService<IRamshaDynamicClaimsTransformer>().TransformAsync(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, host.UserId.ToString())], "trusted-job")));
        Assert.True(claims.IsInRole("Admin"));
    }

    private sealed class Host(WebApplication app, SqliteConnection connection) : IAsyncDisposable
    {
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("dynamic-claims-test-only-signing-key-at-least-32-bytes");
        public WebApplication App => app;
        public Guid UserId { get; } = Guid.NewGuid();
        public Guid RoleId { get; } = Guid.NewGuid();
        public DirectoryQueryCounter Counter { get; private init; } = new();

        public static async Task<Host> Create()
        {
            var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
            var counter = new DirectoryQueryCounter();
            var builder = WebApplication.CreateBuilder(); builder.WebHost.UseTestServer();
            builder.Configuration["ConnectionStrings:Default"] = "Data Source=:memory:";
            builder.Services.AddAuthorization();
            builder.Services.AddSingleton<IRolePermissionKeyProvider, ClaimsRolePermissionKeyProvider>();
            builder.Services.AddScoped(_ => new DbContextOptionsBuilder<IdentityContext>().UseSqlite(connection).AddInterceptors(counter).Options);
            builder.Services.AddRamsha(r => r.AddIdentity());
            builder.Services.AddAuthentication(o => o.DefaultAuthenticateScheme = "dynamic-jwt")
                .AddJwtBearer("dynamic-jwt", o => o.TokenValidationParameters = new()
                {
                    ValidateIssuer = false, ValidateAudience = false, ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Key), ValidateLifetime = true, ClockSkew = TimeSpan.Zero
                })
                .AddCookie("dynamic-cookie", o =>
                {
                    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
                    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
                });
            var permissionStore = new Mock<IPermissionStore>();
            permissionStore.Setup(x => x.IsAssignedAsync("live:test", "R", "Admin")).ReturnsAsync(true);
            builder.Services.AddSingleton(permissionStore.Object);
            var app = builder.Build(); var host = new Host(app, connection) { Counter = counter };
            using (var scope = app.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<IdentityContext>().Database.EnsureCreatedAsync();
            await host.Mutate(db =>
            {
                db.Users.Add(new(host.UserId, "live-user") { NormalizedUserName = "LIVE-USER", PasswordHash = "unused-test-hash" });
                db.Roles.Add(new(host.RoleId, "Admin") { NormalizedName = "ADMIN" }); return Task.CompletedTask;
            });
            app.UseAuthentication(); app.UseAuthorization();
            app.MapGet("/cookie-signin", async (HttpContext http) =>
            {
                await http.SignInAsync("dynamic-cookie", new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, host.UserId.ToString()), new Claim("app-role", "TokenOld"), new Claim("roles", "TokenOld")],
                    "dynamic-cookie", ClaimTypes.Name, "app-role")));
                return Results.Ok();
            });
            foreach (var scheme in new[] { "dynamic-jwt", "dynamic-cookie" })
            {
                var selectedScheme = scheme;
                app.MapGet($"/{scheme}/roles", async (HttpContext http, IRamshaDynamicClaimsTransformer refresh,
                    IRolePermissionKeyProvider roles) =>
                {
                    await http.AuthenticateAsync(selectedScheme); await http.AuthenticateAsync(selectedScheme);
                    var fresh = await refresh.TransformAsync(http.User);
                    return Results.Json(await roles.GetRoleKeysAsync(fresh));
                }).RequireAuthorization(p => p.AddAuthenticationSchemes(scheme).RequireAuthenticatedUser());
                app.MapGet($"/{scheme}/admin", () => Results.Ok())
                    .RequireAuthorization(p => p.AddAuthenticationSchemes(scheme).RequireAuthenticatedUser().RequireRole("Admin"));
                app.MapGet($"/{scheme}/permission", async (HttpContext http, IPermissionStore store, IRolePermissionKeyProvider roles) =>
                    await new RolePermissionValueResolver(store, roles).ResolveAsync(new(
                        new PermissionDefinition { Name = "live:test", Providers = ["R"] }, http.User)) == PermissionStatus.Allow)
                    .RequireAuthorization(p => p.AddAuthenticationSchemes(scheme).RequireAuthenticatedUser());
            }
            await app.StartAsync(); return host;
        }

        public async Task<HttpClient> Client(string scheme)
        {
            var client = app.GetTestClient();
            if (scheme == "dynamic-jwt")
            {
                var jwt = new JwtSecurityToken(claims: [new Claim("sub", UserId.ToString()), new Claim("roles", "TokenOld")],
                    expires: DateTime.UtcNow.AddMinutes(15), signingCredentials: new(new SymmetricSecurityKey(Key), SecurityAlgorithms.HmacSha256));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
            }
            else
            {
                using var response = await client.GetAsync("/cookie-signin");
                client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(x => x.Split(';')[0])));
            }
            return client;
        }

        public async Task Mutate(Func<IdentityContext, Task> action)
        {
            using var scope = app.Services.CreateScope();
            using var unit = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
            await action(db);
            await db.SaveChangesAsync();
            await unit.CompleteAsync();
        }

        public async ValueTask DisposeAsync() { await app.DisposeAsync(); await connection.DisposeAsync(); }
    }
}
