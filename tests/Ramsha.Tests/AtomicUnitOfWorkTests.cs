using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.EntityFrameworkCore;
using Ramsha.UnitOfWork.Abstractions;
using Work = Ramsha.UnitOfWork.UnitOfWork;

namespace Ramsha.Tests;

public class AtomicUnitOfWorkTests
{
    // Different context types and models, one physical database/transaction. Never a merged context.
    public class First(DbContextOptions<First> options) : DbContext(options), IEFDbContext
    { public DbSet<RoleRow> Roles => Set<RoleRow>(); }
    public class Second(DbContextOptions<Second> options) : DbContext(options), IEFDbContext
    { public DbSet<LinkRow> Links => Set<LinkRow>(); }
    public class RoleRow { public int Id { get; set; } }
    public class LinkRow { public int Id { get; set; } }
    private sealed class FailCommit : DbTransactionInterceptor
    {
        public bool Enabled;
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(System.Data.Common.DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => Enabled ? throw new InvalidOperationException("injected commit failure") : ValueTask.FromResult(result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Separate_contexts_share_one_atomic_commit_and_both_rollback_on_commit_failure(bool fail)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        var interceptor = new FailCommit();
        await using var first = new First(new DbContextOptionsBuilder<First>().UseSqlite(connection).AddInterceptors(interceptor).Options);
        await using var second = new Second(new DbContextOptionsBuilder<Second>().UseSqlite(connection).Options);
        await first.Database.ExecuteSqlRawAsync("CREATE TABLE Roles (Id INTEGER PRIMARY KEY); CREATE TABLE Links (Id INTEGER PRIMARY KEY); INSERT INTO Roles VALUES (1); INSERT INTO Links VALUES (1);");
        using var services = new ServiceCollection().BuildServiceProvider();
        using var work = new Work(services); work.Initialize(new() { IsTransactional = true }); work.RequireAtomicTransaction();
        var tx = await first.Database.BeginTransactionAsync();
        await second.Database.UseTransactionAsync(tx.GetDbTransaction());
        var atomic = new EfCoreTransactionApi(tx); atomic.AttendedDbContexts.Add(second);
        work.AddTransactionApi("shared", atomic);
        work.AddDatabaseApi("identity", new EfCoreDatabaseApi(first));
        work.AddDatabaseApi("organization", new EfCoreDatabaseApi(second));
        first.Roles.Remove(await first.Roles.SingleAsync()); second.Links.Remove(await second.Links.SingleAsync());
        var callbacks = 0; work.OnCompleted(() => { callbacks++; return Task.CompletedTask; });
        interceptor.Enabled = fail;
        if (fail)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => work.CompleteAsync());
            await work.RollbackAsync();
        }
        else await work.CompleteAsync();
        Assert.Equal(fail ? 0 : 1, callbacks);
        await first.Database.UseTransactionAsync((System.Data.Common.DbTransaction?)null);
        await second.Database.UseTransactionAsync((System.Data.Common.DbTransaction?)null);
        first.ChangeTracker.Clear(); second.ChangeTracker.Clear();
        Assert.Equal(fail ? 1 : 0, await first.Roles.CountAsync());
        Assert.Equal(fail ? 1 : 0, await second.Links.CountAsync());
    }

    [Fact]
    public async Task Atomic_operation_rejects_independent_connections_before_save_or_any_commit_and_still_rolls_back()
    {
        await using var a = new SqliteConnection("Data Source=:memory:"); await a.OpenAsync();
        await using var b = new SqliteConnection("Data Source=:memory:"); await b.OpenAsync();
        await using var first = new First(new DbContextOptionsBuilder<First>().UseSqlite(a).Options);
        await using var second = new Second(new DbContextOptionsBuilder<Second>().UseSqlite(b).Options);
        await first.Database.EnsureCreatedAsync(); await second.Database.EnsureCreatedAsync();
        first.Roles.Add(new() { Id = 1 }); second.Links.Add(new() { Id = 1 });
        await first.SaveChangesAsync(); await second.SaveChangesAsync();
        using var services = new ServiceCollection().BuildServiceProvider(); using var work = new Work(services);
        work.Initialize(new() { IsTransactional = true }); work.RequireAtomicTransaction();
        var tx = await first.Database.BeginTransactionAsync();
        await second.Database.BeginTransactionAsync();
        var atomic = new EfCoreTransactionApi(tx); atomic.AttendedDbContexts.Add(second);
        // Existing EF provider can enlist independent connections; guarded operations must reject that setup.
        Assert.Throws<InvalidOperationException>(() => work.AddTransactionApi("separate", atomic));
        var callbacks = 0; work.OnCompleted(() => { callbacks++; return Task.CompletedTask; });
        await Assert.ThrowsAsync<InvalidOperationException>(() => work.CompleteAsync());
        await work.RollbackAsync();
        Assert.Equal(0, callbacks);
        Assert.Equal(1, await first.Roles.CountAsync()); Assert.Equal(1, await second.Links.CountAsync());
    }

    [Fact]
    public async Task Guard_also_rejects_multiple_transaction_apis_that_were_enlisted_before_it()
    {
        await using var a = new SqliteConnection("Data Source=:memory:"); await a.OpenAsync();
        await using var b = new SqliteConnection("Data Source=:memory:"); await b.OpenAsync();
        await using var first = new First(new DbContextOptionsBuilder<First>().UseSqlite(a).Options);
        await using var second = new Second(new DbContextOptionsBuilder<Second>().UseSqlite(b).Options);
        using var services = new ServiceCollection().BuildServiceProvider(); using var work = new Work(services);
        work.Initialize(new() { IsTransactional = true });
        work.AddTransactionApi("a", new EfCoreTransactionApi(await first.Database.BeginTransactionAsync()));
        work.AddTransactionApi("b", new EfCoreTransactionApi(await second.Database.BeginTransactionAsync()));
        Assert.Throws<InvalidOperationException>(() => work.RequireAtomicTransaction());
        await Assert.ThrowsAsync<InvalidOperationException>(() => work.CompleteAsync());
        await work.RollbackAsync();
    }
}
