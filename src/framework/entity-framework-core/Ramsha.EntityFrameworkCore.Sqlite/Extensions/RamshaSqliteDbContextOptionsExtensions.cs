using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ramsha.EntityFrameworkCore.Sqlite;

/// <summary>
/// Extension methods for configuring SQLite on <see cref="RamshaDbContextOptions"/>.
/// </summary>
public static class RamshaSqliteDbContextOptionsExtensions
{
    /// <summary>
    /// Configures all DbContexts to use SQLite.
    /// </summary>
    /// <param name="options">The Ramsha DbContext options.</param>
    /// <param name="postgreSqlOptionsAction">Optional callback to further configure SQLite options.</param>
    public static void UseSqlite(
        this RamshaDbContextOptions options,
        Action<SqliteDbContextOptionsBuilder>? postgreSqlOptionsAction = null)
    {
        options.Configure(context =>
        {
            context.UseSqlite(postgreSqlOptionsAction);
        });
    }

    /// <summary>
    /// Configures a specific <typeparamref name="TDbContext"/> to use SQLite.
    /// </summary>
    /// <typeparam name="TDbContext">The target DbContext type.</typeparam>
    /// <param name="options">The Ramsha DbContext options.</param>
    /// <param name="postgreSqlOptionsAction">Optional callback to further configure SQLite options.</param>
    public static void UseSqlite<TDbContext>(
        this RamshaDbContextOptions options,
        Action<SqliteDbContextOptionsBuilder>? postgreSqlOptionsAction = null)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        options.Configure<TDbContext>(context =>
        {
            context.UseSqlite(postgreSqlOptionsAction);
        });
    }
}
