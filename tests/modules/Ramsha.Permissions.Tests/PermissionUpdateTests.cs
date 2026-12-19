using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Domain;
using Ramsha.Permissions.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed class PermissionUpdateTests : IDisposable
{
    private readonly Mock<IPermissionRepository> _repository = new();
    private readonly Mock<IPermissionDefinitionManager> _definitions = new();
    private readonly Mock<IUnitOfWorkManager> _workManager = new();
    private readonly Mock<IUnitOfWork> _work = new();
    private readonly ServiceProvider _services;
    private readonly PermissionManager _manager;
    private readonly List<Permission> _rows = [];
    private int _adds;
    private int _deletes;

    public PermissionUpdateTests()
    {
        var options = new RamshaPermissionOptions();
        options.ValueResolvers.Add<UserResolver>();
        options.ValueResolvers.Add<BranchResolver>();
        _services = new ServiceCollection().AllowPermissionManagementForTests().AddSingleton(_workManager.Object)
            .AddSingleton<UserResolver>().AddSingleton<BranchResolver>().BuildServiceProvider();
        var resolvers = new PermissionProviderResolversManager(_services, Options.Create(options));
        _manager = new PermissionManager(_repository.Object, _definitions.Object, resolvers) { ServiceProvider = _services };
        _workManager.Setup(w => w.Begin(It.Is<UnitOfWorkOptions>(o => o.IsTransactional), true)).Returns(_work.Object);
        _work.Setup(w => w.CompleteAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _work.Setup(w => w.RollbackAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _definitions.Setup(d => d.GetPermissionAsync(It.IsAny<string>()))
            .ReturnsAsync((string name) => name == "missing" ? null : new PermissionDefinition
            {
                Name = name, Providers = name == "restricted" ? ["R"] : []
            });
        _repository.Setup(r => r.GetListAsync(It.IsAny<Expression<Func<Permission, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<Permission, object>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<Permission, bool>> predicate,
                IEnumerable<Expression<Func<Permission, object>>>? _, CancellationToken ct) => _rows.Where(predicate.Compile()).ToList());
        _repository.Setup(r => r.AddAsync(It.IsAny<Permission>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Permission p, bool _, CancellationToken ct) => { _adds++; _rows.Add(p); return p; });
        _repository.Setup(r => r.DeleteRangeAsync(It.IsAny<IEnumerable<Permission>>(), false, It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<Permission> rows, bool _, CancellationToken ct) =>
            {
                foreach (var row in rows.ToArray()) { _deletes++; _rows.Remove(row); }
                return Task.CompletedTask;
            });
    }

    [Fact]
    public async Task Mixed_batch_is_scoped_idempotent_and_leaves_omitted_assignments_unchanged()
    {
        _rows.AddRange(new[]
        {
            Row("remove"), Row("keep"), Row("omitted"), Row("remove", key: "other-user"), Row("remove", provider: "R")
        });
        PermissionInput[] inputs = [new("add", true), new("remove", false), new("keep", true), new("absent", false)];

        Assert.True((await _manager.UpdateAsync("U", "user-1", inputs)).Succeeded);
        Assert.True((await _manager.UpdateAsync("U", "user-1", inputs)).Succeeded);

        Assert.Equal(1, _adds);
        Assert.Equal(1, _deletes);
        Assert.Contains(_rows, p => p.Name == "add" && p.ProviderKey == "user-1" && p.ProviderName == "U");
        Assert.Contains(_rows, p => p.Name == "omitted");
        Assert.Contains(_rows, p => p.Name == "remove" && p.ProviderKey == "other-user");
        Assert.Contains(_rows, p => p.Name == "remove" && p.ProviderName == "R");
        _workManager.Verify(w => w.Begin(It.Is<UnitOfWorkOptions>(o => o.IsTransactional), true), Times.Exactly(2));
        _work.Verify(w => w.CompleteAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Unknown_permission_rejects_entire_batch_before_writes()
    {
        var result = await _manager.UpdateAsync("U", "user-1", [new("valid", true), new("missing", false)]);
        Assert.False(result.Succeeded);
        Assert.Equal(404, (int)result.Status);
        AssertNoWrites();
    }

    [Fact]
    public async Task Unknown_provider_is_rejected()
    {
        Assert.False((await _manager.UpdateAsync("unknown", "user-1", [new("valid", true)])).Succeeded);
        AssertNoWrites();
    }

    [Fact]
    public async Task Cannot_enable_permission_restricted_to_another_provider()
    {
        var result = await _manager.UpdateAsync("U", "user-1", [new("valid", true), new("restricted", true)]);
        Assert.Equal(403, (int)result.Status);
        AssertNoWrites();
    }

    [Fact]
    public async Task Can_remove_legacy_assignment_even_if_definition_now_excludes_provider()
    {
        _rows.Add(Row("restricted"));
        Assert.True((await _manager.UpdateAsync("U", "user-1", [new("restricted", false)])).Succeeded);
        Assert.Empty(_rows);
    }

    [Fact]
    public async Task Disabling_removes_all_legacy_duplicate_rows()
    {
        _rows.AddRange([Row("valid"), Row("valid")]);
        Assert.True((await _manager.UpdateAsync("U", "user-1", [new("valid", false)])).Succeeded);
        Assert.Empty(_rows);
    }

    [Theory]
    [InlineData("", "user-1")]
    [InlineData("U", " ")]
    public async Task Provider_identifiers_are_required(string provider, string key)
    {
        Assert.False((await _manager.UpdateAsync(provider, key, [new("valid", true)])).Succeeded);
        AssertNoWrites();
    }

    [Fact]
    public async Task Invalid_lists_names_and_duplicates_are_rejected()
    {
        IReadOnlyList<PermissionInput>[] batches = [null!, [], [null!], [new(" ", true)],
            [new("valid", true), new("valid", false)],
            Enumerable.Range(0, 1001).Select(i => new PermissionInput($"p{i}", true)).ToArray()];
        foreach (var batch in batches)
            Assert.False((await _manager.UpdateAsync("U", "user-1", batch)).Succeeded);
        AssertNoWrites();
    }

    [Fact]
    public async Task Write_failure_rolls_back_and_never_completes()
    {
        _repository.Setup(r => r.AddAsync(It.IsAny<Permission>(), false, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("write failed"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _manager.UpdateAsync("U", "user-1", [new("valid", true)]));
        _work.Verify(w => w.RollbackAsync(CancellationToken.None), Times.Once);
        _work.Verify(w => w.CompleteAsync(It.IsAny<CancellationToken>()), Times.Never);
        _work.Verify(w => w.Dispose(), Times.Once);
    }

    [Fact]
    public async Task Cancellation_is_forwarded_to_repository_and_completion()
    {
        using var cancellation = new CancellationTokenSource();
        await _manager.UpdateAsync("U", "user-1", [new("valid", true)], cancellation.Token);
        _repository.Verify(r => r.AddAsync(It.IsAny<Permission>(), false, cancellation.Token), Times.Once);
        _work.Verify(w => w.CompleteAsync(cancellation.Token), Times.Once);
    }

    [Fact]
    public async Task Application_service_forwards_a_snapshot_of_the_entire_request()
    {
        var manager = new Mock<IPermissionManager>();
        var request = new UpdatePermissionsRequest("U", "user-1", [new("valid", true)]);
        manager.Setup(m => m.UpdateAsync("U", "user-1", It.IsAny<IReadOnlyList<PermissionInput>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(RamshaResults.Success());
        var options = new RamshaPermissionOptions(); options.ValueResolvers.Add<UserResolver>();
        var service = new Ramsha.Permissions.Application.PermissionsService(manager.Object, _definitions.Object,
            new PermissionProviderResolversManager(_services, Options.Create(options)), _services);
        Assert.True((await service.UpdateAsync(request)).Succeeded);
        manager.Verify(m => m.UpdateAsync("U", "user-1",
            It.Is<IReadOnlyList<PermissionInput>>(p => p.SequenceEqual(request.Permissions) && !ReferenceEquals(p, request.Permissions)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Direct_assignment_catalog_uses_one_exact_scope_query_not_N_plus_one()
    {
        _workManager.Setup(w => w.Begin(It.IsAny<UnitOfWorkOptions>(), false)).Returns(_work.Object);
        _definitions.Setup(d => d.GetPermissionsAsync()).ReturnsAsync([
            new PermissionDefinition { Name = "p1" }, new PermissionDefinition { Name = "p2" }]);
        _rows.AddRange([Row("p1"), Row("p1"), Row("p2", key: "other"), Row("p2", provider: "R")]);
        var result = await _manager.GetAllAsync("U", "user-1");
        Assert.True(result.Single(p => p.Name == "p1").IsAssigned);
        Assert.False(result.Single(p => p.Name == "p2").IsAssigned);
        _repository.Verify(r => r.GetListAsync(It.IsAny<Expression<Func<Permission, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<Permission, object>>>>(), It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.FindAsync(It.IsAny<Expression<Func<Permission, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<Permission, object>>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Single_write_routes_enforce_provider_restrictions_and_clean_all_duplicate_grants()
    {
        Assert.Equal(403, (int)(await _manager.AssignAsync("restricted", "U", "user-1")).Status);
        AssertNoWrites();
        _rows.AddRange([Row("restricted"), Row("restricted")]);
        Assert.True((await _manager.RevokeAsync("restricted", "U", "user-1")).Succeeded);
        Assert.Empty(_rows);
    }

    [Fact]
    public async Task Branch_override_transitions_preserve_legacy_false_as_inherit()
    {
        const string provider = "UCB";
        const string key = "branch-target";
        var deny = new PermissionInput("valid", false) { OverrideState = PermissionOverrideState.Deny };
        Assert.True((await _manager.UpdateAsync(provider, key, [deny])).Succeeded);
        Assert.True(Assert.Single(_rows).IsDenied);
        Assert.True((await _manager.UpdateAsync(provider, key, [deny])).Succeeded);
        Assert.Single(_rows);
        Assert.True((await _manager.AssignAsync("valid", provider, key)).Succeeded);
        Assert.False(Assert.Single(_rows).IsDenied);
        Assert.True((await _manager.UpdateAsync(provider, key, [deny])).Succeeded);
        Assert.True((await _manager.RevokeAsync("valid", provider, key)).Succeeded);
        Assert.Empty(_rows);
        Assert.True((await _manager.UpdateAsync(provider, key, [deny])).Succeeded);
        Assert.True((await _manager.UpdateAsync(provider, key,
            [new("valid", false) { OverrideState = PermissionOverrideState.Inherit }])).Succeeded);
        Assert.Empty(_rows);
    }

    [Fact]
    public async Task Invalid_override_states_reject_entire_batch_before_writes()
    {
        foreach (var (provider, input) in new (string, PermissionInput)[]
        {
            ("U", new("valid", false) { OverrideState = PermissionOverrideState.Deny }),
            ("UCB", new("valid", true) { OverrideState = PermissionOverrideState.Deny }),
            ("UCB", new("valid", false) { OverrideState = PermissionOverrideState.Allow }),
            ("UCB", new("valid", false) { OverrideState = (PermissionOverrideState)99 })
        })
            Assert.False((await _manager.UpdateAsync(provider, "target", [new("other", true), input])).Succeeded);
        AssertNoWrites();
    }

    public class BranchResolver() : PermissionValueResolver("UCB")
    {
        public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context) => Task.FromResult(PermissionStatus.None);
    }

    private void AssertNoWrites()
    {
        Assert.Equal(0, _adds);
        Assert.Equal(0, _deletes);
        _workManager.Verify(w => w.Begin(It.IsAny<UnitOfWorkOptions>(), It.IsAny<bool>()), Times.Never);
    }

    private static Permission Row(string name, string provider = "U", string key = "user-1")
        => new() { Id = Guid.NewGuid(), Name = name, ProviderName = provider, ProviderKey = key };

    public class UserResolver() : PermissionValueResolver("U")
    {
        public override Task<PermissionStatus> ResolveAsync(PermissionResolveContext context) => Task.FromResult(PermissionStatus.None);
    }

    public void Dispose() => _services.Dispose();
}
