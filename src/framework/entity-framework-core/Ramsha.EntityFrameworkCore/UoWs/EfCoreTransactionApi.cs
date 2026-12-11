using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Ramsha.UnitOfWork;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

public class EfCoreTransactionApi : IAtomicTransactionApi, ISupportsRollback
{
    public List<IEFDbContext> AttendedDbContexts { get; }
    public EfCoreTransactionApi(IDbContextTransaction dbContextTransaction)
    {
        DbContextTransaction = dbContextTransaction;
        AttendedDbContexts = [];
    }
    public IDbContextTransaction DbContextTransaction { get; }
    public void EnsureAtomic(IReadOnlyList<IDatabaseApi> databases)
    {
        var transaction = DbContextTransaction.GetDbTransaction();
        foreach (var database in databases)
        {
            if (database is not EfCoreDatabaseApi ef || !ef.DbContext.HasRelationalTransactionManager() ||
                !ReferenceEquals(ef.DbContext.Database.GetDbConnection(), transaction.Connection) ||
                ef.DbContext.Database.CurrentTransaction is not { } current ||
                !ReferenceEquals(current.GetDbTransaction(), transaction))
                throw new InvalidOperationException("Atomic operations require all DbContexts to share the same physical connection and transaction. Configure separate contexts with ExistingConnection; independent databases/transactions are not supported for this operation.");
        }
        foreach (var context in AttendedDbContexts)
            if (!context.HasRelationalTransactionManager() ||
                !ReferenceEquals(context.Database.GetDbConnection(), transaction.Connection) ||
                context.Database.CurrentTransaction is not { } current || !ReferenceEquals(current.GetDbTransaction(), transaction))
                throw new InvalidOperationException("An independently transacted DbContext cannot participate in an atomic operation.");
    }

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

    public void Dispose()
    {
        DbContextTransaction.Dispose();
    }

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
