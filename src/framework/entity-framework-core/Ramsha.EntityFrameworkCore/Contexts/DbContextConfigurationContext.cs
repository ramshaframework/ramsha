using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Context supplied to EF Core DbContext configuration delegates during options creation.
/// </summary>
public class RamshaDbContextConfigurationContext
{
    /// <summary>
    /// Gets the scoped service provider used to resolve DbContext dependencies and interceptors.
    /// </summary>
    public IServiceProvider ServiceProvider { get; }

    /// <summary>
    /// Gets the resolved database connection string.
    /// </summary>
    public string ConnectionString { get; }

    /// <summary>
    /// Gets the optional logical connection string name associated with the DbContext.
    /// </summary>
    public string? ConnectionStringName { get; }

    /// <summary>
    /// Gets an existing <see cref="DbConnection"/> to share within a transactional unit of work, if available.
    /// </summary>
    public DbConnection? ExistingConnection { get; }

    /// <summary>
    /// Gets or sets the EF Core <see cref="DbContextOptionsBuilder"/> being configured.
    /// </summary>
    public DbContextOptionsBuilder DbContextOptions { get; protected set; }

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaDbContextConfigurationContext"/>.
    /// </summary>
    public RamshaDbContextConfigurationContext(
        string connectionString,
        IServiceProvider serviceProvider,
        string? connectionStringName,
        DbConnection? existingConnection)
    {
        ConnectionString = connectionString;
        ServiceProvider = serviceProvider;
        ConnectionStringName = connectionStringName;
        ExistingConnection = existingConnection;

        DbContextOptions = new DbContextOptionsBuilder()
            .UseLoggerFactory(serviceProvider.GetRequiredService<ILoggerFactory>())
            .UseApplicationServiceProvider(serviceProvider);
    }
}

/// <summary>
/// Strongly typed <see cref="RamshaDbContextConfigurationContext"/> for <typeparamref name="TDbContext"/>.
/// </summary>
/// <typeparam name="TDbContext">The DbContext type being configured.</typeparam>
public class RamshaDbContextConfigurationContext<TDbContext> : RamshaDbContextConfigurationContext
    where TDbContext : RamshaEFDbContext<TDbContext>
{
    /// <summary>
    /// Gets the strongly typed <see cref="DbContextOptionsBuilder{TContext}"/> for <typeparamref name="TDbContext"/>.
    /// </summary>
    public new DbContextOptionsBuilder<TDbContext> DbContextOptions => (DbContextOptionsBuilder<TDbContext>)base.DbContextOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="RamshaDbContextConfigurationContext{TDbContext}"/>.
    /// </summary>
    public RamshaDbContextConfigurationContext(
        string connectionString,
        IServiceProvider serviceProvider,
        string? connectionStringName,
        DbConnection? existingConnection)
        : base(
            connectionString,
            serviceProvider,
            connectionStringName,
            existingConnection)
    {
        base.DbContextOptions = new DbContextOptionsBuilder<TDbContext>()
            .UseLoggerFactory(serviceProvider.GetRequiredService<ILoggerFactory>())
            .UseApplicationServiceProvider(serviceProvider);
    }
}
