using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class CurrencyOptions
{
    public ITypeList<IRateProviderFetcher> RateProviderFetchers { get; }
    public ITypeList<IProviderRateValueResolver> RateValueResolvers { get; }
    public ITypeList<ICurrencyDefiner> CurrencyDefiners { get; }
    public ITypeList<IRateProviderDefiner> RateProviderDefiners { get; }
    public string DefaultBaseCurrency { get; set; } = "USD";
    public TimeSpan MinimumFetchInterval { get; set; } = TimeSpan.FromMinutes(1);


    public CurrencyOptions()
    {
        RateProviderFetchers = new TypeList<IRateProviderFetcher>();
        RateValueResolvers = new TypeList<IProviderRateValueResolver>();
        CurrencyDefiners = new TypeList<ICurrencyDefiner>();
        RateProviderDefiners = new TypeList<IRateProviderDefiner>();

    }
}
