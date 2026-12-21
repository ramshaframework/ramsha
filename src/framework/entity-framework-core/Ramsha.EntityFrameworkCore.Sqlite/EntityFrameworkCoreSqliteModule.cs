using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.EntityFrameworkCore.Sqlite;

/// <summary>
/// Ramsha module that configures EF Core to use the SQLite database provider by default.
/// </summary>
public class EntityFrameworkCoreSqliteModule : RamshaModule
{
    /// <summary>
    /// Declares the dependency on <see cref="EntityFrameworkCoreModule"/>.
    /// </summary>
    /// <param name="context">The module registration context.</param>
    public override void Register(RegisterContext context)
    {
        base.Register(context);
        context.DependsOn<EntityFrameworkCoreModule>();
    }

    /// <summary>
    /// Configures <see cref="RamshaDbContextOptions"/> to use SQLite by default.
    /// </summary>
    /// <param name="context">The service configuration context.</param>
    public override void BuildServices(BuildServicesContext context)
    {
        base.BuildServices(context);

        context.Services.Configure<RamshaDbContextOptions>(options =>
        {
            options.Configure(configurationContext =>
            {
                configurationContext.UseSqlite();
            });
        });
    }
}
