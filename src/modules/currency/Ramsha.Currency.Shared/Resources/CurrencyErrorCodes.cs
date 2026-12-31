using Ramsha;

namespace Ramsha.Currency.Shared;

public static class CurrencyErrorCodes
{
    public const string CurrencyNotFound = "Currency.NotFound";
    public const string BaseCurrencyAlreadySet = "Currency.Base.AlreadySet";
    public const string BaseCurrencyNotFound = "Currency.Base.NotFound";
    public const string BaseCurrencyNotFoundAt = "Currency.Base.NotFoundAt";
    public const string ProviderNotFound = "Currency.Provider.NotFound";
    public const string ManualProviderRequired = "Currency.Provider.ManualRequired";
    public const string DuplicateRate = "Currency.Rate.Duplicate";
    public const string RateNotFound = "Currency.Rate.NotFound";
    public const string FetcherNotFound = "Currency.Fetcher.NotFound";
    public const string FetchFailed = "Currency.Fetcher.Failed";
    public const string UnknownProvider = "Currency.Provider.Unknown";
    public const string ResolverUnavailable = "Currency.Resolver.Unavailable";
    public const string ResolverUnavailableForProvider = "Currency.Resolver.UnavailableForProvider";
    public const string RateUnresolved = "Currency.Rate.Unresolved";
    public const string RatesUnresolved = "Currency.Rates.Unresolved";
    public const string ProviderReturnedNoRate = "Currency.Provider.NoRate";
    public const string ProviderReturnedNoRates = "Currency.Provider.NoRates";
    public const string ProviderRateMissing = "Currency.Provider.RateMissing";
    public const string NameRequired = "Currency.NameRequired";
    public const string DecimalPlacesInvalid = "Currency.DecimalPlacesInvalid";
    public const string DeprecatedCurrency = "Currency.Deprecated";
    public const string DifferentCurrenciesRequired = "Currency.Rate.DifferentCurrenciesRequired";
    public const string PositiveRateRequired = "Currency.Rate.PositiveRequired";
    public const string ProviderCodeRequired = "Currency.Provider.CodeRequired";
    public const string FetchIntervalPositive = "Currency.Provider.FetchIntervalPositive";
    public const string BaseAlreadyTerminated = "Currency.Base.AlreadyTerminated";
    public const string FetchLogCompleted = "Currency.FetchLog.Completed";
    public const string InvalidCurrencyCode = RamshaErrorsCodes.InvalidCurrencyCode;
}
