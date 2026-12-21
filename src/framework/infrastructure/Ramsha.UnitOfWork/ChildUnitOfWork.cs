using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.UnitOfWork;

internal class ChildUnitOfWork(IUnitOfWork parent) : IUnitOfWork
{
    public Guid Id => parent.Id;
    public IUnitOfWorkOptions Options => parent.Options;
    public IUnitOfWork? Outer => parent.Outer;
    public bool IsReserved => parent.IsReserved;
    public bool IsDisposed => parent.IsDisposed;
    public bool IsCompleted => parent.IsCompleted;
    public bool IsRolledBack => parent.IsRolledBack;
    public string? ReservationName => parent.ReservationName;
    public IServiceProvider ServiceProvider => parent.ServiceProvider;
    public Dictionary<string, object> Items => parent.Items;

    public void SetOuter(IUnitOfWork? outer) => parent.SetOuter(outer);

    public void Initialize(UnitOfWorkOptions options) => parent.Initialize(options);

    public void Reserve(string reservationName) => parent.Reserve(reservationName);

    public void RequireAtomicTransaction() => parent.RequireAtomicTransaction();

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => parent.SaveChangesAsync(cancellationToken);

    public Task CompleteAsync(CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RollbackAsync(CancellationToken cancellationToken = default)
        => parent.RollbackAsync(cancellationToken);

    public IDatabaseApi? FindDatabaseApi(string key) => parent.FindDatabaseApi(key);

    public void AddDatabaseApi(string key, IDatabaseApi api) => parent.AddDatabaseApi(key, api);

    public IDatabaseApi GetOrAddDatabaseApi(string key, Func<IDatabaseApi> factory)
        => parent.GetOrAddDatabaseApi(key, factory);

    public ITransactionApi? FindTransactionApi(string key) => parent.FindTransactionApi(key);

    public void AddTransactionApi(string key, ITransactionApi api) => parent.AddTransactionApi(key, api);

    public ITransactionApi GetOrAddTransactionApi(string key, Func<ITransactionApi> factory)
        => parent.GetOrAddTransactionApi(key, factory);

    public void Dispose()
    {
    }

    public override string ToString() => $"[UnitOfWork {Id}]";

    public void OnCompleted(Func<Task> handler) => parent.OnCompleted(handler);

    public void EnqueueLocalEvent(UoWLocalEvent @event) => parent.EnqueueLocalEvent(@event);
}
