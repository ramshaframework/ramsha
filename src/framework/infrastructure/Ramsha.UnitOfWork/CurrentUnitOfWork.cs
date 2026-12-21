using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.UnitOfWork;

/// <summary>
/// Default <see cref="ICurrentUnitOfWork"/> implementation backed by <see cref="AsyncLocal{T}"/>.
/// </summary>
public class CurrentUnitOfWork : ICurrentUnitOfWork
{
    private readonly AsyncLocal<IUnitOfWork?> _currentUow;

    /// <inheritdoc />
    public IUnitOfWork? UnitOfWork => _currentUow.Value;

    /// <summary>
    /// Initializes a new instance of <see cref="CurrentUnitOfWork"/>.
    /// </summary>
    public CurrentUnitOfWork()
    {
        _currentUow = new AsyncLocal<IUnitOfWork?>();
    }

    /// <inheritdoc />
    public void SetUnitOfWork(IUnitOfWork? unitOfWork)
    {
        _currentUow.Value = unitOfWork;
    }

    /// <inheritdoc />
    public IUnitOfWork? GetActive()
    {
        var uow = UnitOfWork;

        while (uow != null && (uow.IsReserved || uow.IsDisposed || uow.IsCompleted))
        {
            uow = uow.Outer;
        }

        return uow;
    }
}
