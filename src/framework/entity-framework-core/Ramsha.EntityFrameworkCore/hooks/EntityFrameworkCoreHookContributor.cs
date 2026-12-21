using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ramsha.EntityFrameworkCore;

/// <summary>
/// Initialization hook that applies pending EF Core migrations for all registered
/// <see cref="IRamshaEFDbContext"/> instances during startup.
/// </summary>
public class EntityFrameworkCoreInitHookContributor : IInitHookContributor
{
    /// <inheritdoc />
    public async Task OnInitialize(InitContext context)
    {
        var provider = context.ServiceProvider;
        var dbContexts = provider.GetServices<IRamshaEFDbContext>();
        if (dbContexts != null)
        {
            foreach (var db in dbContexts)
            {
                if (db.Database.GetPendingMigrations().Count() > 0)
                {
                    await db.Database.MigrateAsync();
                }
            }
        }
    }
}
