using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Ramsha.Common.Domain;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Default <see cref="IDbContextProvider{TDbContext}"/> creating and caching EF Core DbContexts
/// per active unit of work, sharing relational connections and transactions when transactional.
/// </summary>
/// <typeparam name="TDbContext">The requested DbContext contract or concrete type.</typeparam>
public class UoWDbContextProvider<TDbContext> : IDbContextProvider<TDbContext>
    where TDbContext : IEFDbContext
{
    /// <summary>Gets or sets the property-injected logger.</summary>
    [Injectable]
    public ILogger<UoWDbContextProvider<TDbContext>> Logger { get; set; }

    /// <summary>Gets the unit of work manager.</summary>
    protected readonly IUnitOfWorkManager UnitOfWorkManager;

    /// <summary>Gets the connection string resolver.</summary>
    protected readonly IConnectionStringResolver ConnectionStringResolver;

    /// <summary>Gets the DbContext replacement type resolver.</summary>
    protected readonly IEfDbContextTypeProvider DbContextTypeProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="UoWDbContextProvider{TDbContext}"/>.
    /// </summary>
    public UoWDbContextProvider(
        IUnitOfWorkManager uowManager,
        IConnectionStringResolver connectionStringResolver,
        IEfDbContextTypeProvider dbContextTypeProvider)
    {
        Logger = NullLogger<UoWDbContextProvider<TDbContext>>.Instance;
        UnitOfWorkManager = uowManager;
        ConnectionStringResolver = connectionStringResolver;
        DbContextTypeProvider = dbContextTypeProvider;
    }

    /// <inheritdoc />
    public async Task<TDbContext> GetDbContextAsync()
    {
        var unitOfWork = UnitOfWorkManager.Current;
        if (unitOfWork == null)
        {
            throw new Exception("A DbContext can only be created inside a unit of work!");
        }

        var dbContextType = DbContextTypeProvider.GetDbContextType(typeof(TDbContext));
        var connectionStringName = ConnectionStringAttribute.GetNameOrNull(dbContextType);
        var connectionString = await ResolveConnectionStringAsync(connectionStringName);
        if (connectionString is null)
        {
            throw new Exception($"no connection string for name: {connectionStringName}");
        }

        var apiKey = $"{dbContextType.FullName}_{connectionString}";

        var databaseApi = unitOfWork.FindDatabaseApi(apiKey);

        if (databaseApi is null)
        {
            databaseApi = new EfCoreDatabaseApi(
                await CreateDbContextAsync(unitOfWork, connectionStringName, connectionString));

            unitOfWork.AddDatabaseApi(apiKey, databaseApi);
        }

        return (TDbContext)((EfCoreDatabaseApi)databaseApi).DbContext;
    }

    /// <summary>Resolves the database connection string for <paramref name="connectionStringName"/>.</summary>
    protected virtual async Task<string?> ResolveConnectionStringAsync(string? connectionStringName = null)
    {
        return await ConnectionStringResolver.ResolveAsync(connectionStringName);
    }

    /// <summary>Creates and initializes a DbContext under an ambient <see cref="DbContextCreationContext"/>.</summary>
    protected virtual async Task<TDbContext> CreateDbContextAsync(IUnitOfWork unitOfWork, string connectionStringName, string connectionString)
    {
        var creationContext = new DbContextCreationContext(connectionStringName, connectionString);
        using (DbContextCreationContext.Use(creationContext))
        {
            var dbContext = await CreateDbContextAsync(unitOfWork);

            if (dbContext is IRamshaEFDbContext ramshaEfDbContext)
            {
                ramshaEfDbContext.Init(new EfDbContextInitContext(unitOfWork));
            }

            return dbContext;
        }
    }

    /// <summary>Creates a DbContext, enlisting it in a transaction if the unit of work is transactional.</summary>
    protected virtual async Task<TDbContext> CreateDbContextAsync(IUnitOfWork unitOfWork)
    {
        return unitOfWork.Options.IsTransactional
            ? await CreateDbContextWithTransactionAsync(unitOfWork)
            : unitOfWork.ServiceProvider.GetRequiredService<TDbContext>();
    }

    /// <summary>
    /// Creates a DbContext bound to a new or existing <see cref="EfCoreTransactionApi"/> for the current connection string.
    /// </summary>
    protected virtual async Task<TDbContext> CreateDbContextWithTransactionAsync(IUnitOfWork unitOfWork)
    {
        var transactionApiKey = $"EntityFrameworkCore_{DbContextCreationContext.Current.ConnectionString}";
        var activeTransaction = unitOfWork.FindTransactionApi(transactionApiKey) as EfCoreTransactionApi;

        if (activeTransaction == null)
        {
            var dbContext = unitOfWork.ServiceProvider.GetRequiredService<TDbContext>();

            try
            {
                var isolationLevel = unitOfWork.Options.IsolationLevel;
                var dbTransaction = isolationLevel.HasValue
                    ? await dbContext.Database.BeginTransactionAsync(isolationLevel.Value)
                    : await dbContext.Database.BeginTransactionAsync();

                unitOfWork.AddTransactionApi(
                    transactionApiKey,
                    new EfCoreTransactionApi(dbTransaction));
            }
            catch (Exception e) when (e is InvalidOperationException || e is NotSupportedException)
            {
                throw new InvalidOperationException("The requested unit of work transaction could not be started. Non-transactional fallback is not permitted.", e);
            }

            return dbContext;
        }

        DbContextCreationContext.Current.ExistingConnection = activeTransaction.DbContextTransaction.GetDbTransaction().Connection;

        var participatingDbContext = unitOfWork.ServiceProvider.GetRequiredService<TDbContext>();

        if (participatingDbContext.HasRelationalTransactionManager())
        {
            if (participatingDbContext.Database.GetDbConnection() == DbContextCreationContext.Current.ExistingConnection)
            {
                await participatingDbContext.Database.UseTransactionAsync(activeTransaction.DbContextTransaction.GetDbTransaction());
            }
            else
            {
                try
                {
                    await participatingDbContext.Database.BeginTransactionAsync();
                }
                catch (Exception e) when (e is InvalidOperationException || e is NotSupportedException)
                {
                    throw new InvalidOperationException("A participating DbContext could not start its required transaction.", e);
                }
            }
        }
        else
        {
            try
            {
                await participatingDbContext.Database.BeginTransactionAsync();
            }
            catch (Exception e) when (e is InvalidOperationException || e is NotSupportedException)
            {
                throw new InvalidOperationException("A participating DbContext could not start its required transaction.", e);
            }
        }

        activeTransaction.AttendedDbContexts.Add(participatingDbContext);

        return participatingDbContext;
    }
}
