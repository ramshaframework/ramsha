using System.Linq.Expressions;
using Moq;
using Ramsha.Authorization;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Domain.Services;

namespace Ramsha.Tests;

public class PermissionStateStoreTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stores_distinguish_allow_deny_and_absence_and_never_treat_a_denial_as_allow(bool cached)
    {
        var rows = new List<Permission>
        {
            new() { Id = Guid.NewGuid(), ProviderName = "UCB", ProviderKey = "target", Name = "Read" },
            new() { Id = Guid.NewGuid(), ProviderName = "UCB", ProviderKey = "target", Name = "Read", IsDenied = true },
            new() { Id = Guid.NewGuid(), ProviderName = "UCB", ProviderKey = "other", Name = "Read" }
        };
        var repository = new Mock<IPermissionRepository>();
        repository.Setup(x => x.ReadOnlyListAsync(It.IsAny<Expression<Func<Permission, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<Permission, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<Permission, bool>> predicate,
                IEnumerable<Expression<Func<Permission, object>>>? _, CancellationToken ct) =>
                (IReadOnlyList<Permission>)rows.Where(predicate.Compile()).ToArray());
        IPermissionStore store = cached ? new RequestScopedPermissionStore(repository.Object) : new PersistPermissionStore(repository.Object);
        Assert.False(await store.IsAssignedAsync("Read", "UCB", "target"));
        Assert.Equal(PermissionStatus.Deny, await store.GetDirectStateAsync("Read", "UCB", "target"));
        Assert.Equal(PermissionStatus.Allow, await store.GetDirectStateAsync("Read", "UCB", "other"));
        Assert.Equal(PermissionStatus.None, await store.GetDirectStateAsync("Missing", "UCB", "target"));
        rows.RemoveAll(x => x.IsDenied);
        if (store is RequestScopedPermissionStore scoped) scoped.Clear();
        Assert.True(await store.IsAssignedAsync("Read", "UCB", "target"));
    }
}
