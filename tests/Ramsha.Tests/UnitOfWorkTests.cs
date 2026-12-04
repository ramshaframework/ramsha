using Microsoft.Extensions.DependencyInjection;
using Ramsha.UnitOfWork.Abstractions;
using Work = Ramsha.UnitOfWork.UnitOfWork;

namespace Ramsha.Tests;

public class UnitOfWorkTests
{
    [Fact]
    public void Identity_is_stable_and_unique_per_instance()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var first = new Work(provider);
        using var second = new Work(provider);
        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.Equal(first.Id, first.Id);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task Drains_handler_and_save_generated_events_before_commit_and_callbacks()
    {
        var order = new List<string>();
        Work work = null!;
        var saves = 0;
        var bus = new Bus(ev =>
        {
            order.Add((string)ev.Data);
            if ((string)ev.Data == "created") work.EnqueueLocalEvent(new("from-handler"));
            return Task.CompletedTask;
        });
        using var provider = new ServiceCollection().AddSingleton<IUnitOfWorkLocalEventBus>(bus).BuildServiceProvider();
        using var uow = work = new Work(provider);
        uow.Initialize(new());
        uow.AddDatabaseApi("db", new Database(() =>
        {
            order.Add("save");
            if (++saves == 2) work.EnqueueLocalEvent(new("from-save"));
            return Task.CompletedTask;
        }));
        uow.AddTransactionApi("tx", new Transaction(() => { order.Add("commit"); return Task.CompletedTask; }));
        uow.OnCompleted(() =>
        {
            Assert.True(work.IsCompleted);
            order.Add("completed");
            return Task.CompletedTask;
        });
        uow.EnqueueLocalEvent(new("created"));

        await uow.CompleteAsync();

        Assert.Equal(new[] { "save", "created", "save", "from-handler", "from-save", "save", "commit", "completed" }, order);
        Assert.Empty(uow.GetLocalEvents());
        await Assert.ThrowsAsync<Exception>(() => uow.CompleteAsync());
    }

    [Fact]
    public async Task Handler_failure_does_not_commit_or_run_callbacks()
    {
        var committed = false;
        var completed = false;
        using var provider = new ServiceCollection()
            .AddSingleton<IUnitOfWorkLocalEventBus>(new Bus(_ => throw new InvalidOperationException("handler failed")))
            .BuildServiceProvider();
        using var uow = new Work(provider);
        uow.AddTransactionApi("tx", new Transaction(() => { committed = true; return Task.CompletedTask; }));
        uow.OnCompleted(() => { completed = true; return Task.CompletedTask; });
        uow.EnqueueLocalEvent(new("event"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CompleteAsync());
        Assert.False(committed);
        Assert.False(completed);
        Assert.False(uow.IsCompleted);
    }

    [Fact]
    public async Task Commit_failure_does_not_run_callbacks()
    {
        var completed = false;
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var uow = new Work(provider);
        uow.AddTransactionApi("tx", new Transaction(() => throw new InvalidOperationException("commit failed")));
        uow.OnCompleted(() => { completed = true; return Task.CompletedTask; });
        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CompleteAsync());
        Assert.False(completed);
        Assert.False(uow.IsCompleted);
    }

    [Fact]
    public async Task Callback_failure_does_not_allow_a_second_commit()
    {
        var commits = 0;
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var uow = new Work(provider);
        uow.AddTransactionApi("tx", new Transaction(() => { commits++; return Task.CompletedTask; }));
        uow.OnCompleted(() => throw new InvalidOperationException("callback failed"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CompleteAsync());
        Assert.True(uow.IsCompleted);
        await Assert.ThrowsAsync<Exception>(() => uow.CompleteAsync());
        Assert.Equal(1, commits);
    }

    [Fact]
    public async Task Unbounded_event_chain_fails_without_committing()
    {
        Work work = null!;
        var committed = false;
        using var provider = new ServiceCollection().AddSingleton<IUnitOfWorkLocalEventBus>(new Bus(ev =>
        {
            work.EnqueueLocalEvent(ev);
            return Task.CompletedTask;
        })).BuildServiceProvider();
        using var uow = work = new Work(provider);
        uow.AddTransactionApi("tx", new Transaction(() => { committed = true; return Task.CompletedTask; }));
        uow.EnqueueLocalEvent(new("loop"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CompleteAsync());
        Assert.False(committed);
    }

    [Fact]
    public async Task Rollback_prevents_completion_and_callbacks()
    {
        var completed = false;
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var uow = new Work(provider);
        uow.OnCompleted(() => { completed = true; return Task.CompletedTask; });
        await uow.RollbackAsync();
        await uow.CompleteAsync();
        Assert.False(uow.IsCompleted);
        Assert.False(completed);
    }

    [Fact]
    public async Task Save_failure_does_not_commit_or_run_callbacks()
    {
        var committed = false;
        var completed = false;
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var uow = new Work(provider);
        uow.AddDatabaseApi("db", new Database(() => throw new InvalidOperationException("save failed")));
        uow.AddTransactionApi("tx", new Transaction(() => { committed = true; return Task.CompletedTask; }));
        uow.OnCompleted(() => { completed = true; return Task.CompletedTask; });
        await Assert.ThrowsAsync<InvalidOperationException>(() => uow.CompleteAsync());
        Assert.False(committed);
        Assert.False(completed);
    }

    [Fact]
    public async Task Cancelled_event_dispatch_does_not_commit()
    {
        var committed = false;
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var uow = new Work(provider);
        uow.AddTransactionApi("tx", new Transaction(() => { committed = true; return Task.CompletedTask; }));
        uow.EnqueueLocalEvent(new("pending"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => uow.CompleteAsync(cancellation.Token));
        Assert.False(committed);
    }

    [Fact]
    public async Task Child_unit_of_work_forwards_post_commit_callbacks_to_parent()
    {
        using var services = new ServiceCollection()
            .AddScoped<Work>()
            .AddSingleton<ICurrentUnitOfWork, Ramsha.UnitOfWork.CurrentUnitOfWork>()
            .AddScoped<IUnitOfWorkManager, Ramsha.UnitOfWork.UnitOfWorkManager>()
            .BuildServiceProvider();
        using var scope = services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        using var parent = manager.Begin(new());
        var invoked = false;
        using (var child = manager.Begin(new()))
        {
            child.OnCompleted(() => { invoked = true; return Task.CompletedTask; });
            await child.CompleteAsync();
            Assert.False(invoked);
        }
        await parent.CompleteAsync();
        Assert.True(invoked);
    }

    private sealed class Database(Func<Task> save) : IDatabaseApi, ISupportsSavingChanges
    {
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => save();
    }

    private sealed class Transaction(Func<Task> commit) : ITransactionApi
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) => commit();
        public void Dispose() { }
    }

    private sealed class Bus(Func<UoWLocalEvent, Task> publish) : IUnitOfWorkLocalEventBus
    {
        public Task Publish(UoWLocalEvent ev, CancellationToken cancellationToken = default) => publish(ev);
        public async Task PublishMany(IEnumerable<UoWLocalEvent> events, CancellationToken cancellationToken = default)
        {
            foreach (var ev in events) await Publish(ev, cancellationToken);
        }
    }
}
