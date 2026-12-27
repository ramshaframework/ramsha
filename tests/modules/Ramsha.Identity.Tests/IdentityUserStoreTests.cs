using System.Linq.Expressions;
using System.Security.Claims;
using Moq;
using Ramsha.Identity.Domain;
using UserStore = Ramsha.Identity.Domain.RamshaIdentityUserStore<Ramsha.Identity.Domain.RamshaIdentityUser, Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid,
    Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>,
    Ramsha.Identity.Domain.RamshaIdentityUserClaim<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityUserLogin<System.Guid>,
    Ramsha.Identity.Domain.RamshaIdentityUserToken<System.Guid>>;

namespace Ramsha.Tests;

public sealed class IdentityUserStoreTests
{
    private readonly Mock<IIdentityUserRepository<RamshaIdentityUser, Guid>> _users = new();
    private readonly Mock<IIdentityRoleRepository<RamshaIdentityRole, Guid>> _roles = new();
    private UserStore Store => new(_users.Object, _roles.Object);

    [Fact]
    public async Task Tokens_are_scoped_by_provider_and_name_and_replaced_without_duplicates()
    {
        var user = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        var store = Store;
        Assert.Null(await store.GetTokenAsync(user, "provider", "access", default));
        await store.SetTokenAsync(user, "provider", "access", "first", default);
        await store.SetTokenAsync(user, "other", "access", "other", default);
        await store.SetTokenAsync(user, "provider", "refresh", "refresh", default);
        await store.SetTokenAsync(user, "provider", "access", "second", default);

        Assert.Equal(3, user.Tokens.Count);
        Assert.Equal("second", await store.GetTokenAsync(user, "provider", "access", default));
        Assert.Equal("other", await store.GetTokenAsync(user, "other", "access", default));
        Assert.Equal("refresh", await store.GetTokenAsync(user, "provider", "refresh", default));
        await store.SetTokenAsync(user, "provider", "access", null, default);
        Assert.Null(await store.GetTokenAsync(user, "provider", "access", default));
        Assert.True(user.HasToken("provider", "access"));
        await store.RemoveTokenAsync(user, "provider", "access", default);
        await store.RemoveTokenAsync(user, "provider", "access", default);
        Assert.False(user.HasToken("provider", "access"));
        Assert.Equal(2, user.Tokens.Count);
    }

    [Fact]
    public async Task Claim_lookup_matches_type_and_value_and_loads_claims()
    {
        var alice = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        alice.AddClaim(new Claim("permission", "read"));
        var bob = new RamshaIdentityUser(Guid.NewGuid(), "bob");
        bob.AddClaim(new Claim("permission", "write"));
        bob.AddClaim(new Claim("other", "read"));
        var users = new[] { alice, bob };
        using var cancellation = new CancellationTokenSource();
        _users.Setup(repository => repository.GetListAsync(It.IsAny<Expression<Func<RamshaIdentityUser, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaIdentityUser, object>>>>(), cancellation.Token))
            .Returns((Expression<Func<RamshaIdentityUser, bool>> criteria,
                IEnumerable<Expression<Func<RamshaIdentityUser, object>>>? includes, CancellationToken _) =>
            {
                Assert.NotNull(includes);
                Assert.Contains(includes!, include => include.Compile()(alice) is ICollection<RamshaIdentityUserClaim<Guid>>);
                return Task.FromResult(users.Where(criteria.Compile()).ToList());
            });

        var store = Store;
        Assert.Same(alice, Assert.Single(await store.GetUsersForClaimAsync(new Claim("permission", "read"), cancellation.Token)));
        Assert.Empty(await store.GetUsersForClaimAsync(new Claim("missing", "read"), cancellation.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(() => store.GetUsersForClaimAsync(null!, default));
    }

    [Fact]
    public async Task Repository_failures_are_reported_and_caller_cancellation_is_preserved()
    {
        var user = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        var store = Store;
        using var cancellation = new CancellationTokenSource();
        _users.Setup(repository => repository.AddAsync(user, false, cancellation.Token)).ReturnsAsync(user);
        _users.Setup(repository => repository.DeleteAsync(user.Id, false, cancellation.Token)).ReturnsAsync(true);
        Assert.True((await store.CreateAsync(user, cancellation.Token)).Succeeded);
        Assert.True((await store.DeleteAsync(user, cancellation.Token)).Succeeded);

        _users.Setup(repository => repository.UpdateAsync(user, cancellation.Token)).ThrowsAsync(new InvalidOperationException("database"));
        Assert.Equal("IdentityOperationFailed", Assert.Single((await store.UpdateAsync(user, cancellation.Token)).Errors).Code);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CreateAsync(user, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.DeleteAsync(user, cancellation.Token));
    }

    [Fact]
    public async Task Token_operations_honor_cancellation_and_update_forwards_the_user()
    {
        var user = new RamshaIdentityUser(Guid.NewGuid(), "alice");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var store = Store;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SetTokenAsync(user, "provider", "access", "value", cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.GetTokenAsync(user, "provider", "access", cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.RemoveTokenAsync(user, "provider", "access", cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.UpdateAsync(user, cancellation.Token));

        _users.Setup(repository => repository.UpdateAsync(user, default)).Returns(Task.CompletedTask);
        Assert.True((await store.UpdateAsync(user, default)).Succeeded);
        _users.Verify(repository => repository.UpdateAsync(user, default), Times.Once);
    }
}
