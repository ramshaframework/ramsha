using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ramsha.UnitOfWork.Abstractions;
using Work = Ramsha.UnitOfWork.UnitOfWork;

namespace Ramsha.Tests;

public sealed class FrameworkRollbackDiagnosticsTests
{
    [Fact]
    public async Task Rollback_logs_each_failure_continues_other_participants_and_preserves_original_error()
    {
        var logger = new Recorder();
        using var services = new ServiceCollection().AddSingleton<ILogger<Work>>(logger).BuildServiceProvider();
        using var work = new Work(services); work.Initialize(new());
        var source = new InvalidOperationException("business failure");
        var attempts = new List<string>();
        work.AddDatabaseApi("private-database-key", new Database(() => throw source, () =>
        { attempts.Add("database-failed"); throw new IOException("database rollback failed"); }));
        work.AddDatabaseApi("other", new Database(() => Task.CompletedTask, () => attempts.Add("database-ok")));
        work.AddTransactionApi("private-transaction-key", new Transaction(() =>
        { attempts.Add("transaction-failed"); throw new IOException("transaction rollback failed"); }));
        work.AddTransactionApi("other", new Transaction(() => attempts.Add("transaction-ok")));
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => work.CompleteAsync());
        Assert.Same(source, thrown);
        await work.RollbackAsync(CancellationToken.None);
        Assert.Equal(new[] { "database-failed", "database-ok", "transaction-failed", "transaction-ok" }, attempts);
        Assert.Equal(2, logger.Entries.Count);
        Assert.All(logger.Entries, entry =>
        {
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.Contains(work.Id.ToString(), entry.Message);
            Assert.Contains("outcome may be uncertain", entry.Message);
            Assert.DoesNotContain("private-database-key", entry.Message);
            Assert.DoesNotContain("private-transaction-key", entry.Message);
            Assert.IsType<IOException>(entry.Exception);
        });
        Assert.True(work.IsRolledBack);
        await work.RollbackAsync();
        Assert.Equal(4, attempts.Count); // Repeated rollback does not repeat participants.
    }

    private sealed class Recorder : ILogger<Work>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception), exception));
    }
    private sealed class Database(Func<Task> save, Action rollback) : IDatabaseApi, ISupportsSavingChanges, ISupportsRollback
    {
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => save();
        public Task RollbackAsync(CancellationToken cancellationToken = default) { rollback(); return Task.CompletedTask; }
    }
    private sealed class Transaction(Action rollback) : ITransactionApi, ISupportsRollback
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken cancellationToken = default) { rollback(); return Task.CompletedTask; }
        public void Dispose() { }
    }
}
