using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ramsha.EntityFrameworkCore.SqlServer;

/// <summary>
/// Extension methods for configuring SQL Server on <see cref="RamshaDbContextOptions"/>.
/// </summary>
public static class RamshaSqlServerDbContextOptionsExtensions
{
    /// <summary>
    /// Configures all DbContexts to use SQL Server.
    /// </summary>
    /// <param name="options">The Ramsha DbContext options.</param>
    /// <param name="sqlServerOptionsAction">Optional callback to further configure SQL Server options.</param>
    public static void UseSqlServer(
        this RamshaDbContextOptions options,
        Action<SqlServerDbContextOptionsBuilder>? sqlServerOptionsAction = null)
    {
        options.Configure(context =>
        {
            context.UseSqlServer(sqlServerOptionsAction);
        });
    }

    /// <summary>
    /// Configures a specific <typeparamref name="TDbContext"/> to use SQL Server.
    /// </summary>
    /// <typeparam name="TDbContext">The target DbContext type.</typeparam>
    /// <param name="options">The Ramsha DbContext options.</param>
    /// <param name="sqlServerOptionsAction">Optional callback to further configure SQL Server options.</param>
    public static void UseSqlServer<TDbContext>(
        this RamshaDbContextOptions options,
        Action<SqlServerDbContextOptionsBuilder>? sqlServerOptionsAction = null)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        options.Configure<TDbContext>(context =>
        {
            context.UseSqlServer(sqlServerOptionsAction);
        });
    }
}
