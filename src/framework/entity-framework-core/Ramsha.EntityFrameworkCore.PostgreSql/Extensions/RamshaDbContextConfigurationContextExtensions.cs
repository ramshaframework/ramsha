using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Ramsha.EntityFrameworkCore.PostgreSql;

/// <summary>
/// Extension methods for configuring a <see cref="RamshaDbContextConfigurationContext"/> with PostgreSQL.
/// </summary>
public static class RamshaPostgreSqlDbContextConfigurationContextExtensions
{
    /// <summary>
    /// Configures the DbContext to use Npgsql PostgreSQL with split-query behavior enabled.
    /// Uses <see cref="RamshaDbContextConfigurationContext.ExistingConnection"/> when present.
    /// </summary>
    /// <param name="context">The DbContext configuration context.</param>
    /// <param name="postgreSqlOptionsAction">Optional callback to further configure Npgsql options.</param>
    public static DbContextOptionsBuilder UsePostgreSql(
        this RamshaDbContextConfigurationContext context,
        Action<NpgsqlDbContextOptionsBuilder>? postgreSqlOptionsAction = null)
    {
        if (context.ExistingConnection != null)
        {
            return context.DbContextOptions.UseNpgsql(context.ExistingConnection, optionsBuilder =>
            {
                optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                postgreSqlOptionsAction?.Invoke(optionsBuilder);
            });
        }

        return context.DbContextOptions.UseNpgsql(context.ConnectionString, optionsBuilder =>
        {
            optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            postgreSqlOptionsAction?.Invoke(optionsBuilder);
        });
    }
}
