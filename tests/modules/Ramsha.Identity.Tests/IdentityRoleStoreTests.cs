using System.Linq.Expressions;
using System.Security.Claims;
using Moq;
using Ramsha.Identity.Domain;
using RoleStore = Ramsha.Identity.Domain.RamshaIdentityRoleStore<Ramsha.Identity.Domain.RamshaIdentityRole, System.Guid,
    Ramsha.Identity.Domain.RamshaIdentityUserRole<System.Guid>, Ramsha.Identity.Domain.RamshaIdentityRoleClaim<System.Guid>>;

namespace Ramsha.Tests;

public sealed class IdentityRoleStoreTests
{
    private readonly Mock<IIdentityRoleRepository<RamshaIdentityRole, Guid>> _roles = new();
    private RoleStore Store => new(_roles.Object);

    [Fact]
    public async Task Create_delete_and_update_forward_the_role_and_cancellation_token()
    {
        var role = new RamshaIdentityRole(Guid.NewGuid(), "Reader");
        using var cancellation = new CancellationTokenSource();
        _roles.Setup(r => r.AddAsync(role, false, cancellation.Token)).ReturnsAsync(role);
        _roles.Setup(r => r.DeleteAsync(role.Id, false, cancellation.Token)).ReturnsAsync(true);
        _roles.Setup(r => r.UpdateAsync(role, cancellation.Token)).Returns(Task.CompletedTask);

        Assert.True((await Store.CreateAsync(role, cancellation.Token)).Succeeded);
        Assert.True((await Store.DeleteAsync(role, cancellation.Token)).Succeeded);
        Assert.True((await Store.UpdateAsync(role, cancellation.Token)).Succeeded);

        _roles.Verify(r => r.AddAsync(role, false, cancellation.Token), Times.Once);
        _roles.Verify(r => r.DeleteAsync(role.Id, false, cancellation.Token), Times.Once);
        _roles.Verify(r => r.UpdateAsync(role, cancellation.Token), Times.Once);
    }

    [Fact]
    public async Task Failed_writes_return_a_stable_identity_error_and_cancellation_is_not_swallowed()
    {
        var role = new RamshaIdentityRole(Guid.NewGuid(), "Reader");
        using var cancellation = new CancellationTokenSource();
        _roles.Setup(r => r.AddAsync(role, false, cancellation.Token)).ThrowsAsync(new InvalidOperationException("database"));
        _roles.Setup(r => r.DeleteAsync(role.Id, false, cancellation.Token)).ThrowsAsync(new InvalidOperationException("database"));
        _roles.Setup(r => r.UpdateAsync(role, cancellation.Token)).ThrowsAsync(new InvalidOperationException("database"));

        Assert.Equal("IdentityOperationFailed", Assert.Single((await Store.CreateAsync(role, cancellation.Token)).Errors).Code);
        Assert.Equal("IdentityOperationFailed", Assert.Single((await Store.DeleteAsync(role, cancellation.Token)).Errors).Code);
        Assert.Equal("IdentityOperationFailed", Assert.Single((await Store.UpdateAsync(role, cancellation.Token)).Errors).Code);

        _roles.Setup(r => r.DeleteAsync(role.Id, false, cancellation.Token)).ReturnsAsync(false);
        Assert.Equal("IdentityOperationFailed", Assert.Single((await Store.DeleteAsync(role, cancellation.Token)).Errors).Code);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Store.CreateAsync(role, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Store.DeleteAsync(role, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Store.UpdateAsync(role, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Store.FindByIdAsync(role.Id.ToString(), cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Store.FindByNameAsync("READER", cancellation.Token));
    }

    [Fact]
    public async Task Repository_cancellation_is_propagated_when_the_token_is_cancelled_during_a_write()
    {
        var role = new RamshaIdentityRole(Guid.NewGuid(), "Reader");
        using var cancellation = new CancellationTokenSource();
        _roles.Setup(r => r.AddAsync(role, false, cancellation.Token))
            .Returns(() =>
            {
                cancellation.Cancel();
                return Task.FromException<RamshaIdentityRole?>(new OperationCanceledException(cancellation.Token));
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Store.CreateAsync(role, cancellation.Token));
        _roles.Verify(r => r.AddAsync(role, false, cancellation.Token), Times.Once);
    }

    [Fact]
    public async Task Reads_include_claims_forward_cancellation_and_propagate_repository_failures()
    {
        var role = new RamshaIdentityRole(Guid.NewGuid(), "Reader") { NormalizedName = "READER" };
        using var cancellation = new CancellationTokenSource();
        _roles.Setup(r => r.FindAsync(role.Id, It.IsAny<IEnumerable<Expression<Func<RamshaIdentityRole, object>>>>(), cancellation.Token))
            .ReturnsAsync(role);
        _roles.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaIdentityRole, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaIdentityRole, object>>>>(), cancellation.Token))
            .Returns((Expression<Func<RamshaIdentityRole, bool>> criteria,
                IEnumerable<Expression<Func<RamshaIdentityRole, object>>>? includes, CancellationToken _) =>
            {
                Assert.NotNull(includes);
                Assert.Contains(includes!, include => include.Compile()(role) is ICollection<RamshaIdentityRoleClaim<Guid>>);
                return Task.FromResult(criteria.Compile()(role) ? role : null);
            });

        Assert.Same(role, await Store.FindByIdAsync(role.Id.ToString(), cancellation.Token));
        Assert.Same(role, await Store.FindByNameAsync("READER", cancellation.Token));
        Assert.Null(await Store.FindByNameAsync("MISSING", cancellation.Token));
        Assert.Null(await Store.FindByIdAsync("not-a-guid", cancellation.Token));

        _roles.Setup(r => r.FindAsync(role.Id, It.IsAny<IEnumerable<Expression<Func<RamshaIdentityRole, object>>>>(), cancellation.Token))
            .ThrowsAsync(new InvalidOperationException("database"));
        _roles.Setup(r => r.FindAsync(It.IsAny<Expression<Func<RamshaIdentityRole, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<RamshaIdentityRole, object>>>>(), cancellation.Token))
            .ThrowsAsync(new InvalidOperationException("database"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store.FindByIdAsync(role.Id.ToString(), cancellation.Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store.FindByNameAsync("READER", cancellation.Token));
    }

    [Fact]
    public async Task Claims_are_mutated_on_the_role_and_null_claims_are_rejected()
    {
        var role = new RamshaIdentityRole(Guid.NewGuid(), "Reader");
        var claim = new Claim("permission", "read");
        var store = Store;
        await store.AddClaimAsync(role, claim);
        var stored = Assert.Single(await store.GetClaimsAsync(role));
        Assert.Equal(claim.Type, stored.Type);
        Assert.Equal(claim.Value, stored.Value);
        await store.RemoveClaimAsync(role, claim);
        Assert.Empty(await store.GetClaimsAsync(role));
        await Assert.ThrowsAsync<ArgumentNullException>(() => store.AddClaimAsync(role, null!));
        await Assert.ThrowsAsync<ArgumentNullException>(() => store.RemoveClaimAsync(role, null!));
    }
}
