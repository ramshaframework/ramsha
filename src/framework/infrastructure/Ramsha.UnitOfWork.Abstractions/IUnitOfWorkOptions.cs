using System.Data;

namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Read-only execution options for a unit of work.
/// </summary>
public interface IUnitOfWorkOptions
{
    /// <summary>
    /// Gets a value indicating whether the unit of work executes within a database transaction.
    /// </summary>
    bool IsTransactional { get; }

    /// <summary>
    /// Gets the optional transaction timeout in milliseconds.
    /// </summary>
    long? Timeout { get; }

    /// <summary>
    /// Gets the optional transaction isolation level.
    /// </summary>
    IsolationLevel? IsolationLevel { get; }
}
