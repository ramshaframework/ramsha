using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Unit-of-work database API wrapper around an EF Core <see cref="IEFDbContext"/>.
/// </summary>
public class EfCoreDatabaseApi : IDatabaseApi, ISupportsSavingChanges
{
    /// <summary>Gets the underlying EF Core DbContext.</summary>
    public IEFDbContext DbContext { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="EfCoreDatabaseApi"/>.
    /// </summary>
    /// <param name="dbContext">The DbContext enlisted in the unit of work.</param>
    public EfCoreDatabaseApi(IEFDbContext dbContext)
    {
        DbContext = dbContext;
    }

    /// <inheritdoc />
    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return DbContext.SaveChangesAsync(cancellationToken);
    }
}
