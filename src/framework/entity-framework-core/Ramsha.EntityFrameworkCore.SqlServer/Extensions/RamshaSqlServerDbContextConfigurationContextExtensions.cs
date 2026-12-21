using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Ramsha.EntityFrameworkCore.SqlServer;

/// <summary>
/// Extension methods for configuring a <see cref="RamshaDbContextConfigurationContext"/> with SQL Server.
/// </summary>
public static class RamshaSqlServerDbContextConfigurationContextExtensions
{
    /// <summary>
    /// Configures the DbContext to use SQL Server with split-query behavior enabled.
    /// Uses <see cref="RamshaDbContextConfigurationContext.ExistingConnection"/> when present.
    /// </summary>
    /// <param name="context">The DbContext configuration context.</param>
    /// <param name="sqlServerOptionsAction">Optional callback to further configure SQL Server options.</param>
    public static DbContextOptionsBuilder UseSqlServer(
        this RamshaDbContextConfigurationContext context,
        Action<SqlServerDbContextOptionsBuilder>? sqlServerOptionsAction = null)
    {
        if (context.ExistingConnection != null)
        {
            return context.DbContextOptions.UseSqlServer(context.ExistingConnection, optionsBuilder =>
            {
                optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                sqlServerOptionsAction?.Invoke(optionsBuilder);
            });
        }

        return context.DbContextOptions.UseSqlServer(context.ConnectionString, optionsBuilder =>
        {
            optionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            sqlServerOptionsAction?.Invoke(optionsBuilder);
        });
    }
}
