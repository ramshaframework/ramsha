using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.UnitOfWork;

/// <summary>
/// Default <see cref="IUnitOfWork"/> implementation coordinating enlisted database APIs,
/// transactions, queued local events, and post-commit completion callbacks.
/// </summary>
public class UnitOfWork : IUnitOfWork
{
    /// <summary>
    /// Default reservation name used for action-scoped units of work.
    /// </summary>
    public const string UnitOfWorkReservationName = RamshaUnitOfWorkReservationNames.ActionUnitOfWorkReservationName;

    private const int MaxLocalEventBatches = 1024;

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<UnitOfWork> _logger;
    private readonly List<UoWLocalEvent> _localEvents = new();
    private readonly Dictionary<string, IDatabaseApi> _databaseApis;
    private readonly Dictionary<string, ITransactionApi> _transactionApis;
    private bool _isCompleting;
    private bool _isRolledback;
    private bool _requiresAtomicTransaction;
    private Exception? _exception;

    internal Action? ReleaseScope { get; set; }

    /// <inheritdoc />
    public Guid Id { get; } = Guid.NewGuid();

    /// <inheritdoc />
    public IServiceProvider ServiceProvider => _serviceProvider;

    /// <inheritdoc />
    public Dictionary<string, object> Items { get; }

    /// <summary>
    /// Gets the list of asynchronous handlers to execute after successful transaction commit.
    /// </summary>
    protected List<Func<Task>> CompletedHandlers { get; } = new List<Func<Task>>();

    /// <inheritdoc />
    public IUnitOfWorkOptions Options { get; private set; } = default!;

    /// <inheritdoc />
    public IUnitOfWork? Outer { get; private set; }

    /// <inheritdoc />
    public bool IsReserved { get; set; }

    /// <inheritdoc />
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    public bool IsCompleted { get; private set; }

    /// <inheritdoc />
    public bool IsRolledBack => _isRolledback;

    /// <inheritdoc />
    public string? ReservationName { get; set; }

    /// <summary>
    /// Initializes a new instance of <see cref="UnitOfWork"/>.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider associated with this unit of work.</param>
    public UnitOfWork(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
        _logger = serviceProvider.GetService<ILogger<UnitOfWork>>() ?? NullLogger<UnitOfWork>.Instance;
        Items = [];
        _databaseApis = [];
        _transactionApis = [];
    }

    /// <inheritdoc />
    public void EnqueueLocalEvent(UoWLocalEvent @event)
    {
        if (@event == null)
        {
            throw new ArgumentNullException(nameof(@event));
        }

        _localEvents.Add(@event);
    }

    /// <summary>
    /// Returns a read-only view of queued local event envelopes.
    /// </summary>
    public IReadOnlyList<object> GetLocalEvents() => _localEvents.AsReadOnly();

    /// <summary>
    /// Removes all queued local events without publishing them.
    /// </summary>
    public void ClearLocalEvents() => _localEvents.Clear();

    /// <inheritdoc />
    public virtual void SetOuter(IUnitOfWork? outer)
    {
        Outer = outer;
    }

    /// <inheritdoc />
    public void RequireAtomicTransaction()
    {
        _requiresAtomicTransaction = true;
        EnsureAtomicTransaction();
    }

    private void EnsureAtomicTransaction()
    {
        if (!_requiresAtomicTransaction)
        {
            return;
        }

        if (Options?.IsTransactional != true)
        {
            throw new InvalidOperationException("Atomic operations require a transactional unit of work.");
        }

        if (_transactionApis.Count == 0 && _databaseApis.Count == 0)
        {
            return;
        }

        if (_transactionApis.Count != 1 || _transactionApis.Values.Single() is not IAtomicTransactionApi atomic)
        {
            throw new InvalidOperationException(
                "Atomic operations require a single supported physical transaction across all databases.");
        }

        atomic.EnsureAtomic(GetAllActiveDatabaseApis());
    }

    /// <inheritdoc />
    public virtual void AddDatabaseApi(string key, IDatabaseApi api)
    {
        if (_databaseApis.ContainsKey(key))
        {
            throw new Exception("This unit of work already contains a database API for the given key.");
        }

        _databaseApis.Add(key, api);
        EnsureAtomicTransaction();
    }

    /// <inheritdoc />
    public virtual IDatabaseApi GetOrAddDatabaseApi(string key, Func<IDatabaseApi> factory)
    {
        if (_databaseApis.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var api = factory();
        AddDatabaseApi(key, api);
        return api;
    }

    /// <inheritdoc />
    public virtual ITransactionApi? FindTransactionApi(string key)
    {
        return _transactionApis.TryGetValue(key, out var existing) ? existing : default;
    }

    /// <inheritdoc />
    public virtual void AddTransactionApi(string key, ITransactionApi api)
    {
        if (_transactionApis.ContainsKey(key))
        {
            throw new Exception("This unit of work already contains a transaction API for the given key.");
        }

        _transactionApis.Add(key, api);
        EnsureAtomicTransaction();
    }

    /// <inheritdoc />
    public IDatabaseApi? FindDatabaseApi(string key)
    {
        return _databaseApis.TryGetValue(key, out var existing) ? existing : default;
    }

    /// <inheritdoc />
    public ITransactionApi GetOrAddTransactionApi(string key, Func<ITransactionApi> factory)
    {
        if (_transactionApis.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var api = factory();
        AddTransactionApi(key, api);
        return api;
    }

    /// <inheritdoc />
    public virtual void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        var release = ReleaseScope;
        ReleaseScope = null;

        try
        {
            DisposeTransactions();
        }
        finally
        {
            release?.Invoke();
        }
    }

    private void DisposeTransactions()
    {
        foreach (var transactionApi in GetAllActiveTransactionApis())
        {
            try
            {
                transactionApi.Dispose();
            }
            catch
            {
            }
        }
    }

    /// <inheritdoc />
    public void Reserve(string reservationName)
    {
        ReservationName = reservationName;
        IsReserved = true;
    }

    /// <inheritdoc />
    public virtual async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (_isRolledback)
        {
            return;
        }

        EnsureAtomicTransaction();
        foreach (var databaseApi in GetAllActiveDatabaseApis())
        {
            if (databaseApi is ISupportsSavingChanges supportsSavingChangesDatabaseApi)
            {
                await supportsSavingChangesDatabaseApi.SaveChangesAsync(cancellationToken);
            }
        }
    }

    /// <summary>
    /// Returns an immutable snapshot of all enlisted database APIs.
    /// </summary>
    public virtual IReadOnlyList<IDatabaseApi> GetAllActiveDatabaseApis()
    {
        return _databaseApis.Values.ToImmutableList();
    }

    /// <summary>
    /// Returns an immutable snapshot of all enlisted transaction APIs.
    /// </summary>
    public virtual IReadOnlyList<ITransactionApi> GetAllActiveTransactionApis()
    {
        return _transactionApis.Values.ToImmutableList();
    }

    /// <inheritdoc />
    public virtual async Task CompleteAsync(CancellationToken cancellationToken = default)
    {
        if (_isRolledback)
        {
            return;
        }

        PreventMultipleComplete();

        try
        {
            _isCompleting = true;
            await SaveChangesAsync(cancellationToken);

            var batches = 0;
            while (_localEvents.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (++batches > MaxLocalEventBatches)
                {
                    throw new InvalidOperationException("Local events did not settle within the unit of work batch limit.");
                }

                // Publish a snapshot: handlers and SaveChanges may enqueue more events.
                var batch = _localEvents.ToArray();
                _localEvents.Clear();
                var publisher = _serviceProvider.GetRequiredService<IUnitOfWorkLocalEventBus>();
                await publisher.PublishMany(batch, cancellationToken).ConfigureAwait(false);
                await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            await CommitTransactionsAsync(cancellationToken);
            IsCompleted = true;

            // Run only after a successful commit. A callback failure must not make
            // an already committed unit of work appear uncommitted or retryable.
            await OnCompletedAsync();
        }
        catch (Exception ex)
        {
            _exception = ex;
            throw;
        }
    }

    /// <inheritdoc />
    public virtual void OnCompleted(Func<Task> handler)
    {
        CompletedHandlers.Add(handler);
    }

    /// <summary>
    /// Invokes all registered post-commit completion handlers in registration order.
    /// </summary>
    protected virtual async Task OnCompletedAsync()
    {
        foreach (var handler in CompletedHandlers)
        {
            await handler.Invoke();
        }
    }

    private void PreventMultipleComplete()
    {
        if (IsCompleted || _isCompleting)
        {
            throw new Exception("Completion has already been requested for this unit of work.");
        }
    }

    /// <summary>
    /// Commits all active transaction APIs after validating atomic transaction requirements.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    protected virtual async Task CommitTransactionsAsync(CancellationToken cancellationToken)
    {
        EnsureAtomicTransaction();
        foreach (var transaction in GetAllActiveTransactionApis())
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    /// <inheritdoc />
    public virtual async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        if (_isRolledback)
        {
            return;
        }

        _isRolledback = true;

        await RollbackAllAsync(cancellationToken);
    }

    /// <summary>
    /// Rolls back all database and transaction APIs that implement <see cref="ISupportsRollback"/>,
    /// logging individual participant failures without aborting remaining rollbacks.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    protected virtual async Task RollbackAllAsync(CancellationToken cancellationToken)
    {
        foreach (var databaseApi in GetAllActiveDatabaseApis())
        {
            if (databaseApi is ISupportsRollback supportsRollbackDatabaseApi)
            {
                try
                {
                    await supportsRollbackDatabaseApi.RollbackAsync(cancellationToken);
                }
                catch (Exception rollbackError)
                {
                    _logger.LogError(
                        rollbackError,
                        "Rollback failed for database participant {ParticipantType} in unit {UnitOfWorkId}; outcome may be uncertain",
                        databaseApi.GetType().FullName,
                        Id);
                }
            }
        }

        foreach (var transactionApi in GetAllActiveTransactionApis())
        {
            if (transactionApi is ISupportsRollback supportsRollbackTransactionApi)
            {
                try
                {
                    await supportsRollbackTransactionApi.RollbackAsync(cancellationToken);
                }
                catch (Exception rollbackError)
                {
                    _logger.LogError(
                        rollbackError,
                        "Rollback failed for transaction participant {ParticipantType} in unit {UnitOfWorkId}; outcome may be uncertain",
                        transactionApi.GetType().FullName,
                        Id);
                }
            }
        }
    }

    /// <inheritdoc />
    public void Initialize(UnitOfWorkOptions options)
    {
        if (Options != null)
        {
            throw new Exception("This unit of work has already been initialized.");
        }

        Options = options;
        IsReserved = false;
    }
}
