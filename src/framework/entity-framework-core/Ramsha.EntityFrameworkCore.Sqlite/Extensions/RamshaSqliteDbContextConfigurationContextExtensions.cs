using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ramsha.EntityFrameworkCore.Sqlite;

/// <summary>
/// Extension methods for configuring a <see cref="RamshaDbContextConfigurationContext"/> with SQLite.
/// </summary>
public static class RamshaSqliteDbContextConfigurationContextExtensions
{
    /// <summary>
    /// Configures the DbContext to use SQLite with split-query behavior enabled.
    /// Uses <see cref="RamshaDbContextConfigurationContext.ExistingConnection"/> when present.
    /// </summary>
    /// <param name="context">The DbContext configuration context.</param>
    /// <param name="sqliteOptionsAction">Optional callback to further configure SQLite options.</param>
    public static DbContextOptionsBuilder UseSqlite(
        this RamshaDbContextConfigurationContext context,
        Action<SqliteDbContextOptionsBuilder>? sqliteOptionsAction = null)
    {
        if (context.ExistingConnection != null)
        {
            return context.DbContextOptions.UseSqlite(context.ExistingConnection, optionsBuilder =>
            {
                optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                sqliteOptionsAction?.Invoke(optionsBuilder);
            });
        }

        return context.DbContextOptions.UseSqlite(context.ConnectionString, optionsBuilder =>
        {
            optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            sqliteOptionsAction?.Invoke(optionsBuilder);
        });
    }

    /// <summary>
    /// Configures the DbContext to use SQLite with the specified <paramref name="connection"/>,
    /// preferring <see cref="RamshaDbContextConfigurationContext.ExistingConnection"/> if already set.
    /// </summary>
    /// <param name="context">The DbContext configuration context.</param>
    /// <param name="connection">The database connection to use when no existing connection is set.</param>
    /// <param name="sqliteOptionsAction">Optional callback to further configure SQLite options.</param>
    public static DbContextOptionsBuilder UseSqlite(
        this RamshaDbContextConfigurationContext context,
        DbConnection connection,
        Action<SqliteDbContextOptionsBuilder>? sqliteOptionsAction = null)
    {
        if (context.ExistingConnection != null)
        {
            return context.DbContextOptions.UseSqlite(context.ExistingConnection, optionsBuilder =>
            {
                optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                sqliteOptionsAction?.Invoke(optionsBuilder);
            });
        }

        return context.DbContextOptions.UseSqlite(connection, optionsBuilder =>
        {
            optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            sqliteOptionsAction?.Invoke(optionsBuilder);
        });
    }
}
