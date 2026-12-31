using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddCurrencyCoreServices(this IServiceCollection services)
        {

            services.AddSingleton<InMemoryCurrencyDefinitionStore>();
            services.AddTransient<ICurrencyDefinitionStore>(p => p.GetRequiredService<InMemoryCurrencyDefinitionStore>());

            services.AddSingleton<InMemoryRateProviderDefinitionStore>();
            services.AddTransient<IRateProviderDefinitionStore>(p => p.GetRequiredService<InMemoryRateProviderDefinitionStore>());


            services.AddSingleton<NoneExchangeRateStore>();
            services.TryAddTransient<IExchangeRateStore>(p => p.GetRequiredService<NoneExchangeRateStore>());

            services.AddSingleton<NoneRateFetchLogStore>();
            services.AddSingleton<IRateFetchLogStore>(p => p.GetRequiredService<NoneRateFetchLogStore>());

            services.AddTransient<IExchangeRateResolver, ExchangeRateResolver>();


            services.AddScoped<IProviderRateValueResolverManager, ProviderRateValueResolverManager>();
            services.AddScoped<IRateProviderFetcherManager, RateProviderFetcherManager>();


            services.AddTransient<IExchangeRateFetcher, ExchangeRateFetcher>();

            // rateValueResolver

            var rateValueResolverInterfaceType = typeof(IProviderRateValueResolver);

            var rateValueResolvers = RamshaTypeHelpers.GetImplementationTypes<CurrencyDomainModule>(rateValueResolverInterfaceType);
            foreach (var resolver in rateValueResolvers)
            {
                services.AddTransient(rateValueResolverInterfaceType, resolver);
                services.AddTransient(resolver);
            }

            // currencyDefinitions
            var definitionProviderInterfaceType = typeof(ICurrencyDefiner);
            var definitionProviderTypes = RamshaTypeHelpers.GetImplementationTypes<CurrencyDomainModule>(definitionProviderInterfaceType);
            foreach (var provider in definitionProviderTypes)
            {
                services.AddTransient(provider);

                services.AddTransient(definitionProviderInterfaceType, provider);
            }

            // rateProviderDefinitions
            var rateProviderDefinitionProviderInterfaceType = typeof(IRateProviderDefiner);
            var rateProviderDefinitionProviderTypes = RamshaTypeHelpers.GetImplementationTypes<CurrencyDomainModule>(rateProviderDefinitionProviderInterfaceType);
            foreach (var provider in rateProviderDefinitionProviderTypes)
            {
                services.AddTransient(provider);

                services.AddTransient(rateProviderDefinitionProviderInterfaceType, provider);
            }

            // fetchers
            var rateFetcherInterfaceType = typeof(IRateProviderFetcher);

            var rateFetchers = RamshaTypeHelpers.GetImplementationTypes<CurrencyDomainModule>(rateFetcherInterfaceType);
            foreach (var fetcher in rateFetchers)
            {
                services.AddTransient(rateFetcherInterfaceType, fetcher);
                services.AddTransient(fetcher);
            }


            services.Configure<CurrencyOptions>(options =>
            {
                options.RateValueResolvers.Add<MemoryRateValueResolver>();
                options.CurrencyDefiners.Add<DefaultCurrencyDefinition>();
                options.RateProviderDefiners.Add<DefaultRateProviderDefinition>();

                options.RateProviderFetchers.Add<MemoryRateProviderFetcher>();
            });


            services.AddScoped<ICrossRateCalculator, DefaultCrossRateCalculator>();

            return services;
        }

        /// <summary>Replaces the no-op rate store with the repository-backed domain implementation.</summary>
        public static IServiceCollection AddCurrencyDomainService(this IServiceCollection services)
        {
            services.Replace(ServiceDescriptor.Transient(typeof(IExchangeRateStore), typeof(ExchangeRateStore)));

            return services;
        }
    }
}
