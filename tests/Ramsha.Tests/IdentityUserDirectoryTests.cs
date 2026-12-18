using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Domain;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Domain;
using Ramsha.UnitOfWork.Abstractions;
using IdentityContext = Ramsha.Identity.Persistence.IdentityDbContext<Ramsha.Identity.Domain.RamshaIdentityUser, Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid, Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserLogin<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserToken<System.Guid>>;

namespace Ramsha.Tests;

public partial class IdentityRoleFlagsTests
{
    [Fact]
    public async Task User_directory_role_enrichment_is_a_single_batched_join()
    {
        var counter = new DirectoryQueryCounter();
        await using var host = await Host.Create(interceptor: counter); using var client = host.Admin();
        await host.SeedRole("Everyone", true, false);
        for (var i = 0; i < 5; i++) await host.CreateUser(client, $"User{i}");
        counter.Commands.Clear();
        var page = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>("/api/users/query?pageSize=5"))!;
        Assert.Equal(5, page.Items.Count); Assert.All(page.Items, user => Assert.Equal(new[] { "Everyone" }, user.Roles));
        Assert.Single(counter.Commands.Where(sql => sql.Contains("JOIN", StringComparison.OrdinalIgnoreCase) &&
            sql.Contains("RamshaIdentityUserRoles", StringComparison.Ordinal)));
        counter.Commands.Clear();
        var legacy = (await client.GetFromJsonAsync<List<RamshaIdentityUserDto>>("/api/users"))!;
        Assert.Equal(5, legacy.Count);
        Assert.Single(counter.Commands.Where(sql => sql.Contains("JOIN", StringComparison.OrdinalIgnoreCase) &&
            sql.Contains("RamshaIdentityUserRoles", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task User_directory_query_filters_before_paging_enriches_global_roles_and_preserves_legacy_array()
    {
        await using var host = await Host.Create(); using var client = host.Admin();
        var roleId = await host.SeedRole("DirectoryReader", false, false);
        var alice = await host.CreateUser(client, "alice");
        var bob = await host.CreateUser(client, "bob");
        var carol = await host.CreateUser(client, "carol");
        using (var scope = host.App.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            using var unit = services.GetRequiredService<IUnitOfWorkManager>().Begin(new());
            var manager = services.GetRequiredService<UserManager<RamshaIdentityUser>>();
            var a = (await manager.FindByIdAsync(alice))!;
            a.LockoutEnabled = true; a.LockoutEnd = DateTimeOffset.UtcNow.AddDays(1);
            a.EmailConfirmed = true; a.PhoneNumber = "12345678";
            Assert.True((await manager.UpdateAsync(a)).Succeeded);
            Assert.True((await manager.AddToRoleAsync(a, "DirectoryReader")).Succeeded);
            var b = (await manager.FindByIdAsync(bob))!;
            b.LockoutEnabled = false; b.LockoutEnd = DateTimeOffset.UtcNow.AddDays(1); // Not locked without enablement.
            Assert.True((await manager.UpdateAsync(b)).Succeeded);
            var c = (await manager.FindByIdAsync(carol))!;
            c.LockoutEnabled = true; c.LockoutEnd = DateTimeOffset.UtcNow.AddDays(-1);
            Assert.True((await manager.UpdateAsync(c)).Succeeded);
            await unit.CompleteAsync();
        }
        var legacy = (await client.GetFromJsonAsync<List<RamshaIdentityUserDto>>("/api/users"))!;
        Assert.Equal(3, legacy.Count);
        var enriched = Assert.Single(legacy, x => x.Id == alice);
        Assert.True(enriched.IsLockedOut); Assert.Equal(new[] { "DirectoryReader" }, enriched.Roles);
        Assert.False(Assert.Single(legacy, x => x.Id == bob).IsLockedOut);
        Assert.False(Assert.Single(legacy, x => x.Id == carol).IsLockedOut);
        var detail = (await client.GetFromJsonAsync<RamshaIdentityUserDto>($"/api/users/{alice}"))!;
        Assert.Equal(enriched.Roles, detail.Roles);
        var first = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>("/api/users/query?pageSize=1"))!;
        var second = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>("/api/users/query?pageNumber=2&pageSize=1"))!;
        Assert.Equal(3, first.TotalCount); Assert.Single(first.Items); Assert.NotEqual(first.Items[0].Id, second.Items[0].Id);
        var filtered = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>(
            "/api/identity/users/query?search=ALICE&role=directoryreader&emailConfirmed=true&isLockedOut=true"))!;
        Assert.Equal(1, filtered.TotalCount); Assert.Equal(alice, Assert.Single(filtered.Items).Id);
        var unlocked = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>("/api/users/query?isLockedOut=false"))!;
        Assert.Equal(2, unlocked.TotalCount); Assert.All(unlocked.Items, x => Assert.False(x.IsLockedOut));
        var phone = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>("/api/users/query?search=3456"))!;
        Assert.Equal(alice, Assert.Single(phone.Items).Id);
        var email = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>("/api/users/query?search=EXAMPLE.TEST&pageSize=500"))!;
        Assert.Equal(3, email.TotalCount); Assert.Equal(100, email.PageSize);
        var unknownRole = (await client.GetFromJsonAsync<PagedResultDto<RamshaIdentityUserDto>>("/api/users/query?role=Missing"))!;
        Assert.Empty(unknownRole.Items); Assert.Equal(0, unknownRole.TotalCount);
        using var response = await client.GetAsync("/api/users/query");
        Assert.True(response.Headers.CacheControl?.NoStore);

        // The module-independent directory used by Organization also counts/pages in SQL.
        using (var scope = host.App.Services.CreateScope())
        {
            var finder = scope.ServiceProvider.GetRequiredService<IUserFinder<Guid>>();
            var page = await finder.QueryAsync("ALICE", [Guid.Parse(alice), Guid.Parse(bob)], null, 1, 1);
            Assert.Equal(1, page.TotalCount); Assert.True(Assert.Single(page.Items).IsLockedOut);
            Assert.Empty((await finder.QueryAsync(includeUserIds: [])).Items);
            Assert.Equal(2, (await finder.QueryAsync(excludeUserIds: [Guid.Parse(alice)])).TotalCount);
        }
    }

    [Fact]
    public async Task User_directory_query_uses_the_existing_user_read_policy_for_both_routes()
    {
        await using var host = await Host.Create();
        using var anonymous = host.App.GetTestClient();
        foreach (var route in new[] { "/api/users/query", "/api/identity/users/query" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(route)).StatusCode);
        using var ordinary = host.App.GetTestClient(); ordinary.DefaultRequestHeaders.Add("Test-User", "ordinary");
        foreach (var route in new[] { "/api/users/query", "/api/identity/users/query" })
            Assert.Equal(HttpStatusCode.Forbidden, (await ordinary.GetAsync(route)).StatusCode);
    }
}
