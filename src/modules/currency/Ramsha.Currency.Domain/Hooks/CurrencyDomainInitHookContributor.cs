using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class CurrencyDomainInitHookContributor(
    IOptions<CurrencyOptions> options,
    ICurrencyDefinitionStore currencyDefStore,
    IRateProviderDefinitionStore rateProviderDefStore,
IServiceProvider serviceProvider

) : IInitHookContributor
{
    public async Task OnInitialize(InitContext context)
    {
        using var scope = serviceProvider.CreateScope();
        IRepository<Currency, CurrencyCode> currencyRepo = scope.ServiceProvider.GetRequiredService<IRepository<Currency, CurrencyCode>>();
        IRepository<ExchangeRateProvider, Guid> providerRepo = scope.ServiceProvider.GetRequiredService<IRepository<ExchangeRateProvider, Guid>>();
        IRepository<BaseCurrencySetting> primaryCurrencySettingRepo = scope.ServiceProvider.GetRequiredService<IRepository<BaseCurrencySetting>>();

        var currencyDefs = await currencyDefStore.GetAllAsync();
        var rateProviderDefs = await rateProviderDefStore.GetAllAsync();
        var rateProviderCodes = rateProviderDefs.Select(x => x.Code);
        var allCurrencies = await currencyRepo.GetListAsync();
        var allProviders = await providerRepo.GetListAsync();

        List<Currency> currenciesToAdd = [];
        List<ExchangeRateProvider> providersToAdd = [];

        // add currencyDefs
        foreach (var currencyDef in currencyDefs)
        {
            var id = new CurrencyCode(currencyDef.Code);
            var existCurrency = allCurrencies.FirstOrDefault(x => x.Id == id);
            if (existCurrency is null)
            {
                var currency = Currency.Create(
                    id,
                    currencyDef.DisplayName,
                    currencyDef.DecimalPlaces,
                    currencyDef.Symbol);

                var allProvidersExist = currencyDef.Providers.All(x => rateProviderCodes.Contains(x));
                if (!allProvidersExist && currencyDef.Providers.Count != 0)
                {
                    throw new Exception($"one or more providers for currency {currencyDef.Code} are not exist, make sure to define all providers");
                }
                currency.SetProviders(currencyDef.Providers);
                currenciesToAdd.Add(currency);
            }

        }
        if (currenciesToAdd.Count > 0)
        {
            await currencyRepo.AddRangeAsync(currenciesToAdd, true);
        }

        // add rateProviderDefs

        foreach (var providerDef in rateProviderDefs)
        {
            var existProvider = allProviders.FirstOrDefault(x => x.Code == providerDef.Code);
            if (existProvider is null)
            {
                var provider = ExchangeRateProvider.Create(
                    providerDef.Code,
                    providerDef.DisplayName,
                    providerDef.Method,
                    providerDef.Kind,
                    providerDef.FetchInterval);


                providersToAdd.Add(provider);
            }
        }

        if (providersToAdd.Count > 0)
        {
            await providerRepo.AddRangeAsync(providersToAdd, true);
        }


        // default base currency

        var defaultBaseCurrencyCode = new CurrencyCode(options.Value.DefaultBaseCurrency);
        var defaultBaseCurrency = await primaryCurrencySettingRepo
        .FindAsync(x => x.Code == defaultBaseCurrencyCode && x.OwnerId == null);

        if (defaultBaseCurrency is null)
        {
            var current = await primaryCurrencySettingRepo.FindAsync(
            x => x.OwnerId == null && x.EffectiveToUtc == null);
            if (current is not null)
            {
                current.Terminate(DateTime.UtcNow);
            }

            var setting = BaseCurrencySetting.Create(
            null,
            defaultBaseCurrencyCode);

            await primaryCurrencySettingRepo.AddAsync(setting);
        }
    }
}
