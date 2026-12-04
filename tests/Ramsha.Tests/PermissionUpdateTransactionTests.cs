using System.Linq.Expressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Permissions.Domain;
using Ramsha.UnitOfWork.Abstractions;
using Work = Ramsha.UnitOfWork.UnitOfWork;

namespace Ramsha.Tests;

public class PermissionUpdateTransactionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Bulk_update_commits_or_rolls_back_all_rows_in_sqlite(bool failAfterSave)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AssignmentsDb>().UseSqlite(connection).Options;
        await using var db = new AssignmentsDb(options);
        await db.Database.EnsureCreatedAsync();
        db.Add(new Permission { Id = Guid.NewGuid(), Name = "remove", ProviderName = "U", ProviderKey = "user-1" });
        await db.SaveChangesAsync();
        db.FailAfterSave = failAfterSave;

        var repository = new Mock<IPermissionRepository>();
        repository.Setup(r => r.GetListAsync(It.IsAny<Expression<Func<Permission, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<Permission, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<Permission, bool>> predicate,
                IEnumerable<Expression<Func<Permission, object>>>? _, CancellationToken ct) => db.Set<Permission>().Where(predicate).ToListAsync(ct));
        repository.Setup(r => r.AddAsync(It.IsAny<Permission>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Permission row, bool _, CancellationToken ct) => { db.Add(row); return row; });
        repository.Setup(r => r.DeleteRangeAsync(It.IsAny<IEnumerable<Permission>>(), false, It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<Permission> rows, bool _, CancellationToken ct) =>
            {
                db.RemoveRange(rows);
                return Task.CompletedTask;
            });
        var definitions = new Mock<IPermissionDefinitionManager>();
        definitions.Setup(d => d.GetPermissionAsync(It.IsAny<string>()))
            .ReturnsAsync((string name) => new PermissionDefinition { Name = name });
        var workManager = new Mock<IUnitOfWorkManager>();
        var resolverOptions = new RamshaPermissionOptions();
        resolverOptions.ValueResolvers.Add<PermissionUpdateTests.UserResolver>();
        using var services = new ServiceCollection().AddSingleton(workManager.Object)
            .AddSingleton<PermissionUpdateTests.UserResolver>().BuildServiceProvider();
        workManager.Setup(w => w.Begin(It.Is<UnitOfWorkOptions>(o => o.IsTransactional), true)).Returns(() =>
        {
            var work = new Work(services);
            work.Initialize(new() { IsTransactional = true });
            work.AddDatabaseApi("sqlite", new Database(db));
            work.AddTransactionApi("sqlite", new Transaction(db.Database.BeginTransaction()));
            return work;
        });
        var manager = new PermissionManager(repository.Object, definitions.Object,
            new PermissionProviderResolversManager(services, Options.Create(resolverOptions))) { ServiceProvider = services };

        if (failAfterSave)
            await Assert.ThrowsAsync<InvalidOperationException>(() => manager.UpdateAsync("U", "user-1", [new("add", true), new("remove", false)]));
        else
            Assert.True((await manager.UpdateAsync("U", "user-1", [new("add", true), new("remove", false)])).Succeeded);

        // A separate context checks persisted SQL data, not EF's pending tracked state.
        await using var verification = new AssignmentsDb(options);
        var names = await verification.Set<Permission>().Select(p => p.Name).ToListAsync();
        Assert.Equal(new[] { failAfterSave ? "remove" : "add" }, names);
    }

    private sealed class AssignmentsDb(DbContextOptions<AssignmentsDb> options) : DbContext(options)
    {
        public bool FailAfterSave { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Permission>().HasKey(p => p.Id);
        }
        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var result = await base.SaveChangesAsync(cancellationToken);
            if (FailAfterSave) throw new InvalidOperationException("Failure after SQL writes, before commit.");
            return result;
        }
    }

    private sealed class Database(AssignmentsDb db) : IDatabaseApi, ISupportsSavingChanges
    {
        public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed class Transaction(IDbContextTransaction transaction) : ITransactionApi, ISupportsRollback
    {
        public Task CommitAsync(CancellationToken cancellationToken = default) => transaction.CommitAsync(cancellationToken);
        public Task RollbackAsync(CancellationToken cancellationToken = default) => transaction.RollbackAsync(cancellationToken);
        public void Dispose() => transaction.Dispose();
    }
}
