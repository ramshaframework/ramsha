using Microsoft.Extensions.DependencyInjection;
using Ramsha.EntityFrameworkCore;

namespace Ramsha.Currency.Persistence;

/// <summary>
/// Persistence module registering the currency DbContext, its repositories,
/// and the background exchange-rate fetch worker.
/// </summary>
public class CurrencyPersistenceModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<CurrencyDomainModule>()
            .DependsOn<EntityFrameworkCoreModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddRamshaDbContext<ICurrencyDbContext, CurrencyDbContext>(
            o => o.AddDefaultRepositories<ICurrencyDbContext>(includeAllEntities: true));

        context.Services.AddHostedService<ExchangeRateFetchWorker>();
    }
}
