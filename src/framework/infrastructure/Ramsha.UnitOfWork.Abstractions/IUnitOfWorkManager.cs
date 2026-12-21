namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Begins, reserves, and manages the lifecycle of ambient <see cref="IUnitOfWork"/> instances.
/// </summary>
public interface IUnitOfWorkManager
{
    /// <summary>
    /// Gets the current active unit of work, or <see langword="null"/> if none is active.
    /// </summary>
    IUnitOfWork? Current { get; }

    /// <summary>
    /// Begins a new unit of work, or joins the current active one when <paramref name="requiresNew"/> is <see langword="false"/>.
    /// </summary>
    /// <param name="options">Execution options for the unit of work.</param>
    /// <param name="requiresNew">When <see langword="true"/>, always starts a new independent unit of work.</param>
    IUnitOfWork Begin(UnitOfWorkOptions options, bool requiresNew = false);

    /// <summary>
    /// Reserves a named unit of work slot that can later be initialized by <see cref="BeginReserved"/> or <see cref="TryBeginReserved"/>.
    /// </summary>
    /// <param name="reservationName">The logical reservation name.</param>
    /// <param name="requiresNew">When <see langword="true"/>, always creates a new reserved slot.</param>
    IUnitOfWork Reserve(string reservationName, bool requiresNew = false);

    /// <summary>
    /// Initializes an existing reserved unit of work matching <paramref name="reservationName"/>, throwing if none is found.
    /// </summary>
    /// <param name="reservationName">The logical reservation name.</param>
    /// <param name="options">Execution options to apply.</param>
    void BeginReserved(string reservationName, UnitOfWorkOptions options);

    /// <summary>
    /// Attempts to initialize an existing reserved unit of work matching <paramref name="reservationName"/>.
    /// </summary>
    /// <param name="reservationName">The logical reservation name.</param>
    /// <param name="options">Execution options to apply.</param>
    /// <returns><see langword="true"/> if a matching reservation was found and initialized; otherwise, <see langword="false"/>.</returns>
    bool TryBeginReserved(string reservationName, UnitOfWorkOptions options);
}
