namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Coordinates database APIs, transactions, local events, and completion callbacks as a single logical operation.
/// </summary>
public interface IUnitOfWork : IDatabaseApiContainer, ITransactionApiContainer, IDisposable
{
    /// <summary>
    /// Gets the unique identifier for this unit of work instance.
    /// </summary>
    Guid Id { get; }

    /// <summary>
    /// Gets an arbitrary key/value dictionary scoped to the lifetime of this unit of work.
    /// </summary>
    Dictionary<string, object> Items { get; }

    /// <summary>
    /// Gets the enclosing outer unit of work, if any.
    /// </summary>
    IUnitOfWork? Outer { get; }

    /// <summary>
    /// Gets the options with which this unit of work was initialized.
    /// </summary>
    IUnitOfWorkOptions Options { get; }

    /// <summary>
    /// Initializes a newly created or reserved unit of work with the given <paramref name="options"/>.
    /// </summary>
    /// <param name="options">Unit-of-work execution options.</param>
    void Initialize(UnitOfWorkOptions options);

    /// <summary>
    /// Sets the enclosing outer unit of work.
    /// </summary>
    /// <param name="outer">The outer unit of work, or <see langword="null"/>.</param>
    void SetOuter(IUnitOfWork? outer);

    /// <summary>
    /// Gets a value indicating whether this unit of work is currently reserved and awaiting initialization.
    /// </summary>
    bool IsReserved { get; }

    /// <summary>
    /// Gets a value indicating whether this unit of work has been disposed.
    /// </summary>
    bool IsDisposed { get; }

    /// <summary>
    /// Gets a value indicating whether this unit of work has committed successfully.
    /// </summary>
    bool IsCompleted { get; }

    /// <summary>
    /// Built-in units expose rollback-only state; default preserves custom implementations.
    /// </summary>
    bool IsRolledBack => false;

    /// <summary>
    /// Gets the reservation name when this unit of work was reserved, or <see langword="null"/>.
    /// </summary>
    string? ReservationName { get; }

    /// <summary>
    /// Marks this unit of work as reserved under <paramref name="reservationName"/>.
    /// </summary>
    /// <param name="reservationName">The logical reservation name.</param>
    void Reserve(string reservationName);

    /// <summary>
    /// Require one physical transaction for all enlisted databases, including future
    /// enlistments. Reject unsupported configurations before saving or committing.
    /// </summary>
    void RequireAtomicTransaction();

    /// <summary>
    /// Flushes pending changes across all enlisted database APIs supporting save operations.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves changes, dispatches queued local events, commits transactions, and invokes completion handlers.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task CompleteAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the unit of work as rolled back and rolls back all participating database and transaction APIs.
    /// </summary>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task RollbackAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Registers work that runs only after successful transaction commit.
    /// </summary>
    /// <param name="handler">The asynchronous callback to execute after commit.</param>
    void OnCompleted(Func<Task> handler);

    /// <summary>
    /// Enqueues a local event to be dispatched before transactions are committed.
    /// </summary>
    /// <param name="event">The local event envelope to enqueue.</param>
    void EnqueueLocalEvent(UoWLocalEvent @event);
}
