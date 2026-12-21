namespace Ramsha.UnitOfWork.Abstractions;

/// <summary>
/// Gets or sets the ambient <see cref="IUnitOfWork"/> for the current asynchronous execution flow.
/// </summary>
public interface IUnitOfWorkAccessor
{
    /// <summary>
    /// Gets the current ambient unit of work, or <see langword="null"/> if none is set.
    /// </summary>
    IUnitOfWork? UnitOfWork { get; }

    /// <summary>
    /// Sets the current ambient unit of work.
    /// </summary>
    /// <param name="unitOfWork">The unit of work to assign, or <see langword="null"/> to clear it.</param>
    void SetUnitOfWork(IUnitOfWork? unitOfWork);
}
