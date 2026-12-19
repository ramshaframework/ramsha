using System.Data;
using System.Linq.Expressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Caching;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Localization;
using Ramsha.LocalMessaging.Abstractions;
using Ramsha.Translations.Application;
using Ramsha.Translations.Domain;
using Ramsha.Translations.Persistence;
using Ramsha.UnitOfWork.Abstractions;
using Work = Ramsha.UnitOfWork.UnitOfWork;

namespace Ramsha.Tests;

// Real SQLite/UoW/interceptor/event-handler tests; repository adapters are mocks
// that route operations to the DbContext owned by the current test unit of work.
internal sealed class TranslationTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly List<Context> _contexts = [];
    private readonly ServiceProvider _services;
    private Context _currentDb = null!;
    private Work? _currentWork;
    public Mock<ILanguageRepository> Languages { get; } = new();
    public Mock<ITranslationRepository> Translations { get; } = new();
    public Mock<IUnitOfWorkManager> WorkManager { get; } = new();
    public Mock<IRamshaCache> Cache { get; } = new();
    public bool FailAfterSave { get; set; }
    public bool FailCommit { get; set; }
    public List<string> Order { get; } = [];
    public LanguageManager Manager => _services.GetRequiredService<LanguageManager>();
    public TranslationsManager TextManager => _services.GetRequiredService<TranslationsManager>();
    public IServiceProvider Services => _services;

    public TranslationTestDatabase()
    {
        _connection.Open();
        WorkManager.SetupGet(m => m.Current).Returns(() => _currentWork is { IsDisposed: false, IsCompleted: false } ? _currentWork : null);
        Cache.Setup(c => c.RemoveByTagAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback(() => Order.Add("invalidate")).Returns(ValueTask.CompletedTask);
        var definitions = new ResourceDefinitions();
        definitions.Add("App");
        var provider = new Mock<IResourcesDefinitionsProvider>();
        provider.Setup(p => p.GetAllResourcesAsync()).ReturnsAsync(definitions.Values.ToList());
        _services = new ServiceCollection().AddSingleton(WorkManager.Object).AddSingleton(Cache.Object)
            .AddSingleton<LanguageManager>(sp => new LanguageManager(Languages.Object) { ServiceProvider = sp })
            .AddSingleton<TranslationsManager>(sp => new TranslationsManager(Translations.Object, Languages.Object, provider.Object) { ServiceProvider = sp })
            .AddSingleton<IUnitOfWorkLocalEventBus>(new Bus(new TranslationValueUpdatedDomainEventHandler(Cache.Object, WorkManager.Object)))
            .BuildServiceProvider();
        using (var db = OpenContext()) db.Database.EnsureCreated();
        WorkManager.Setup(m => m.Begin(It.IsAny<UnitOfWorkOptions>(), true)).Returns((UnitOfWorkOptions options, bool _) =>
        {
            _currentDb = OpenContext();
            _contexts.Add(_currentDb);
            _currentWork = new Work(_services);
            _currentWork.Initialize(options);
            _currentWork.AddDatabaseApi("sqlite", new Database(_currentDb, this));
            _currentWork.AddTransactionApi("sqlite", new Transaction(_currentDb.Database.BeginTransaction(options.IsolationLevel ?? IsolationLevel.Serializable), this));
            return _currentWork;
        });
        Wire<Language, ILanguageRepository>(Languages);
        Wire<Translation, ITranslationRepository>(Translations);
    }

    public Context OpenContext() => new(new DbContextOptionsBuilder<Context>().UseSqlite(_connection)
        .AddInterceptors(new DomainEventToUnitOfWorkInterceptor(WorkManager.Object)).Options);

    private void Wire<TEntity, TRepository>(Mock<TRepository> repository)
        where TEntity : class, IEntity where TRepository : class, IRepository<TEntity>
    {
        repository.Setup(r => r.FindAsync(It.IsAny<Expression<Func<TEntity, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<TEntity, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<TEntity, bool>> predicate, IEnumerable<Expression<Func<TEntity, object>>>? _, CancellationToken ct)
                => _currentDb.Set<TEntity>().FirstOrDefaultAsync(predicate, ct));
        repository.Setup(r => r.GetListAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken ct) => _currentDb.Set<TEntity>().ToListAsync(ct));
        repository.Setup(r => r.GetListAsync(It.IsAny<Expression<Func<TEntity, bool>>>(),
            It.IsAny<IEnumerable<Expression<Func<TEntity, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<TEntity, bool>> predicate, IEnumerable<Expression<Func<TEntity, object>>>? _, CancellationToken ct)
                => _currentDb.Set<TEntity>().Where(predicate).ToListAsync(ct));
        repository.Setup(r => r.AddAsync(It.IsAny<TEntity>(), false, It.IsAny<CancellationToken>()))
            .ReturnsAsync((TEntity entity, bool _, CancellationToken ct) => { _currentDb.Add(entity); return entity; });
        repository.Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<TEntity>>(), false, It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<TEntity> entities, bool _, CancellationToken ct) => { _currentDb.AddRange(entities); return Task.CompletedTask; });
        repository.Setup(r => r.DeleteAsync(It.IsAny<TEntity>(), false, It.IsAny<CancellationToken>()))
            .Returns((TEntity entity, bool _, CancellationToken ct) => { _currentDb.Remove(entity); return Task.CompletedTask; });
    }

    internal sealed class Context(DbContextOptions<Context> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ConfigureTranslations();
    }

    private sealed class Database(Context db, TranslationTestDatabase test) : IDatabaseApi, ISupportsSavingChanges
    {
        public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            await db.SaveChangesAsync(cancellationToken);
            if (test.FailAfterSave) throw new InvalidOperationException("Failure after SQL writes.");
        }
    }

    private sealed class Transaction(IDbContextTransaction transaction, TranslationTestDatabase test) : ITransactionApi, ISupportsRollback
    {
        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            if (test.FailCommit) throw new InvalidOperationException("Commit failed.");
            await transaction.CommitAsync(cancellationToken);
            test.Order.Add("commit");
        }
        public Task RollbackAsync(CancellationToken cancellationToken = default) => transaction.RollbackAsync(cancellationToken);
        public void Dispose() => transaction.Dispose();
    }

    private sealed class Bus(TranslationValueUpdatedDomainEventHandler handler) : IUnitOfWorkLocalEventBus
    {
        public Task Publish(UoWLocalEvent ev, CancellationToken cancellationToken = default)
            => ev.Data is TranslationValueUpdatedDomainEvent message ? handler.HandleAsync(message, cancellationToken) : Task.CompletedTask;
        public async Task PublishMany(IEnumerable<UoWLocalEvent> events, CancellationToken cancellationToken = default)
        {
            foreach (var ev in events) await Publish(ev, cancellationToken);
        }
    }

    public void Dispose()
    {
        foreach (var db in _contexts) db.Dispose();
        _services.Dispose();
        _connection.Dispose();
    }
}
