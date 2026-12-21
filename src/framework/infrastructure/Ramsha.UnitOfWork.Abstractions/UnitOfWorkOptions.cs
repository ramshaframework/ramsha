using System.Data;

namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Mutable implementation of <see cref="IUnitOfWorkOptions"/> passed when beginning a unit of work.
/// </summary>
public class UnitOfWorkOptions : IUnitOfWorkOptions
{
    /// <inheritdoc />
    public bool IsTransactional { get; set; }

    /// <inheritdoc />
    public long? Timeout { get; set; }

    /// <inheritdoc />
    public IsolationLevel? IsolationLevel { get; set; }
}
