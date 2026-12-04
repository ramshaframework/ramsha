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
        _services = new ServiceCollection().AddSingleton(_workManager.Object)
            .AddSingleton<UserResolver>().BuildServiceProvider();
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
    public async Task Application_service_forwards_the_entire_request()
    {
        var manager = new Mock<IPermissionManager>();
        var request = new UpdatePermissionsRequest("U", "user-1", [new("valid", true)]);
        manager.Setup(m => m.UpdateAsync("U", "user-1", request.Permissions, It.IsAny<CancellationToken>()))
            .ReturnsAsync(RamshaResults.Success());
        var service = new Ramsha.Permissions.Application.PermissionsService(manager.Object, _definitions.Object,
            new PermissionProviderResolversManager(_services, Options.Create(new RamshaPermissionOptions())));
        Assert.True((await service.UpdateAsync(request)).Succeeded);
        manager.Verify(m => m.UpdateAsync("U", "user-1", request.Permissions, It.IsAny<CancellationToken>()), Times.Once);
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
