using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Context passed to <see cref="IRamshaEFDbContext.Init"/> when a DbContext is first enlisted in a unit of work.
/// </summary>
public class EfDbContextInitContext
{
    /// <summary>
    /// Gets the active unit of work enlisting the DbContext.
    /// </summary>
    public IUnitOfWork UnitOfWork { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="EfDbContextInitContext"/>.
    /// </summary>
    /// <param name="unitOfWork">The active unit of work.</param>
    public EfDbContextInitContext(IUnitOfWork unitOfWork)
    {
        UnitOfWork = unitOfWork;
    }
}
