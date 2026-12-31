using Microsoft.Extensions.DependencyInjection;
using Ramsha.Common.Application;
using Ramsha.Currency.Contracts;
using Ramsha.Currency.Domain;

namespace Ramsha.Currency.Application;

/// <summary>
/// Application module registering currency and exchange rate services.
/// </summary>
public class CurrencyApplicationModule : RamshaModule
{
    /// <inheritdoc />
    public override void Register(RegisterContext context)
        => context.DependsOn<CurrencyContractsModule>()
            .DependsOn<CurrencyDomainModule>()
            .DependsOn<CommonApplicationModule>();

    /// <inheritdoc />
    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddRamshaService<ICurrencyService, CurrencyService>();
        context.Services.AddRamshaService<IExchangeRateService, ExchangeRateService>();
    }
}
