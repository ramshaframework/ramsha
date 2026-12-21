using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Ramsha.EntityFrameworkCore.PostgreSql;

/// <summary>
/// Extension methods for configuring PostgreSQL on <see cref="RamshaDbContextOptions"/>.
/// </summary>
public static class RamshaPostgreSqlDbContextOptionsExtensions
{
    /// <summary>
    /// Configures all DbContexts to use PostgreSQL.
    /// </summary>
    /// <param name="options">The Ramsha DbContext options.</param>
    /// <param name="postgreSqlOptionsAction">Optional callback to further configure Npgsql options.</param>
    public static void UsePostgreSql(
        this RamshaDbContextOptions options,
        Action<NpgsqlDbContextOptionsBuilder>? postgreSqlOptionsAction = null)
    {
        options.Configure(context =>
        {
            context.UsePostgreSql(postgreSqlOptionsAction);
        });
    }

    /// <summary>
    /// Configures a specific <typeparamref name="TDbContext"/> to use PostgreSQL.
    /// </summary>
    /// <typeparam name="TDbContext">The target DbContext type.</typeparam>
    /// <param name="options">The Ramsha DbContext options.</param>
    /// <param name="postgreSqlOptionsAction">Optional callback to further configure Npgsql options.</param>
    public static void UsePostgreSql<TDbContext>(
        this RamshaDbContextOptions options,
        Action<NpgsqlDbContextOptionsBuilder>? postgreSqlOptionsAction = null)
        where TDbContext : RamshaEFDbContext<TDbContext>
    {
        options.Configure<TDbContext>(context =>
        {
            context.UsePostgreSql(postgreSqlOptionsAction);
        });
    }
}
