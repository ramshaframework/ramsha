using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Unit-of-work atomic transaction API wrapping an EF Core <see cref="IDbContextTransaction"/>
/// and tracking any additional DbContexts participating in the same connection/transaction.
/// </summary>
public class EfCoreTransactionApi : IAtomicTransactionApi, ISupportsRollback
{
    /// <summary>Gets the additional DbContexts enlisted alongside the primary transaction owner.</summary>
    public List<IEFDbContext> AttendedDbContexts { get; }

    /// <summary>Gets the primary EF Core transaction.</summary>
    public IDbContextTransaction DbContextTransaction { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="EfCoreTransactionApi"/>.
    /// </summary>
    /// <param name="dbContextTransaction">The active EF Core transaction.</param>
    public EfCoreTransactionApi(IDbContextTransaction dbContextTransaction)
    {
        DbContextTransaction = dbContextTransaction;
        AttendedDbContexts = [];
    }

    /// <inheritdoc />
    public void EnsureAtomic(IReadOnlyList<IDatabaseApi> databases)
    {
        var transaction = DbContextTransaction.GetDbTransaction();
        foreach (var database in databases)
        {
            if (database is not EfCoreDatabaseApi ef ||
                !ef.DbContext.HasRelationalTransactionManager() ||
                !ReferenceEquals(ef.DbContext.Database.GetDbConnection(), transaction.Connection) ||
                ef.DbContext.Database.CurrentTransaction is not { } current ||
                !ReferenceEquals(current.GetDbTransaction(), transaction))
            {
                throw new InvalidOperationException("Atomic operations require all DbContexts to share the same physical connection and transaction. Configure separate contexts with ExistingConnection; independent databases/transactions are not supported for this operation.");
            }
        }

        foreach (var context in AttendedDbContexts)
        {
            if (!context.HasRelationalTransactionManager() ||
                !ReferenceEquals(context.Database.GetDbConnection(), transaction.Connection) ||
                context.Database.CurrentTransaction is not { } current ||
                !ReferenceEquals(current.GetDbTransaction(), transaction))
            {
                throw new InvalidOperationException("An independently transacted DbContext cannot participate in an atomic operation.");
            }
        }
    }

    /// <inheritdoc />
    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        foreach (var dbContext in AttendedDbContexts)
        {
            if (dbContext.HasRelationalTransactionManager() &&
                dbContext.Database.GetDbConnection() == DbContextTransaction.GetDbTransaction().Connection)
            {
                continue;
            }

            await dbContext.Database.CommitTransactionAsync();
        }

        await DbContextTransaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DbContextTransaction.Dispose();
    }

    /// <inheritdoc />
    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        foreach (var dbContext in AttendedDbContexts)
        {
            if (dbContext.HasRelationalTransactionManager() &&
                dbContext.Database.GetDbConnection() == DbContextTransaction.GetDbTransaction().Connection)
            {
                continue;
            }

            await dbContext.Database.RollbackTransactionAsync();
        }

        await DbContextTransaction.RollbackAsync(cancellationToken);
    }
}
