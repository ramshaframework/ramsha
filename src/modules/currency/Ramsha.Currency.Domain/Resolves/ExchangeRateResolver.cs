using Microsoft.Extensions.Logging;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class ExchangeRateResolver(
    ICurrencyDefinitionStore definitionStore,
    IProviderRateValueResolverManager valueResolver,
    ICrossRateCalculator crossRateCalculator,
    ILogger<ExchangeRateResolver> logger) : IExchangeRateResolver
{

    public async Task<RamshaResult<decimal?>> ResolverAsync(
   SingleExchangeRateQueryParams query,
   string? provider = null,
   CancellationToken ct = default)
    {
        var fromCurrency = await definitionStore.FindAsync(query.From);
        if (fromCurrency is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [query.From]);

        var toCurrency = await definitionStore.FindAsync(query.To);
        if (toCurrency is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [query.To]);

        if (string.Equals(query.From, query.To, StringComparison.OrdinalIgnoreCase))
            return 1m;

        var resolvers = FilterResolvers(provider, fromCurrency, toCurrency, out var filterError);
        if (resolvers is null) return filterError!;

        var errors = new List<string>();

        foreach (var resolver in resolvers)
        {

            var direct = await resolver.ResolverAsync(query, ct);
            if (direct.Status == RateValueResolverStatus.Found && direct.Rate.HasValue)
                return direct.Rate.Value;

            if (direct.Status == RateValueResolverStatus.Error)
            {
                errors.Add($"{resolver.ProviderCode}: {direct.Error}");
                continue;
            }

            if (resolver.PivotCurrency is { Length: > 0 } pivot)
            {
                var tri = await crossRateCalculator.GetCalculatedAsync(resolver, query, pivot, ct);
                if (tri.Status == RateValueResolverStatus.Found) return tri.Rate;
                if (tri.Status == RateValueResolverStatus.Error) errors.Add($"{resolver.ProviderCode}: {tri.Error}");
            }
        }

        LogResolverErrors(errors);
        return RamshaResults.Invalid(code: CurrencyErrorCodes.RateUnresolved, arguments: [query.From, query.To]);
    }


    public async Task<RamshaResult<IReadOnlyDictionary<string, decimal>>> ResolverAsync(
     MultiExchangeRateQueryParams query,
     string? provider = null,
     CancellationToken ct = default)
    {
        var fromCurrency = await definitionStore.FindAsync(query.From);
        if (fromCurrency is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [query.From]);

        var toCurrencies = new List<CurrencyDefinition>(query.To.Count());
        foreach (var code in query.To)
        {
            var to = await definitionStore.FindAsync(code);
            if (to is null)
                return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [code]);
            toCurrencies.Add(to);
        }

        var resolvers = FilterResolvers(provider, fromCurrency, toCurrencies, out var filterError);
        if (resolvers is null)
            return filterError!;

        var errors = new List<string>();

        foreach (var resolver in resolvers)
        {
            var direct = await resolver.ResolverAsync(query, ct);

            var result = new Dictionary<string, decimal>(query.To.Count(), StringComparer.OrdinalIgnoreCase);
            var missing = new List<string>();

            foreach (var code in query.To)
            {
                if (string.Equals(query.From, code, StringComparison.OrdinalIgnoreCase))
                {
                    result[code] = 1m;
                    continue;
                }

                if (direct.Status == RateValueResolverStatus.Found
                    && direct.Rates is not null
                    && direct.Rates.TryGetValue(code, out var r)
                    && r.HasValue)
                {
                    result[code] = r.Value;
                }
                else
                {
                    missing.Add(code);
                }
            }

            if (direct.Status == RateValueResolverStatus.Error)
                errors.Add($"{resolver.ProviderCode}: {direct.Error}");

            if (missing.Count == 0)
                return result;

            if (string.IsNullOrWhiteSpace(resolver.PivotCurrency))
                continue;

            var triangulated = await crossRateCalculator.GetCalculatedAsync(
                resolver, resolver.PivotCurrency, query, missing, ct);

            if (triangulated.Status == RateValueResolverStatus.Error && triangulated.Error is not null)
                errors.Add($"{resolver.ProviderCode}: {triangulated.Error}");

            if (triangulated.Status == RateValueResolverStatus.Found && triangulated.Rates is not null)
            {
                foreach (var (code, rate) in triangulated.Rates)
                {
                    if (rate.HasValue)
                        result[code] = rate.Value;
                }

                missing = query.To
                    .Where(c => !result.ContainsKey(c))
                    .ToList();

                if (missing.Count == 0)
                    return result;
            }

            errors.Add($"{resolver.ProviderCode}: unresolved {string.Join(",", missing)}");
        }

        LogResolverErrors(errors);
        return RamshaResults.Invalid(code: CurrencyErrorCodes.RatesUnresolved, arguments: [query.From, string.Join(", ", query.To)]);
    }

    private List<IProviderRateValueResolver>? FilterResolvers(
    string? provider,
    CurrencyDefinition fromCurrency,
    CurrencyDefinition toCurrency,
    out RamshaErrorResult? filterError)
    => FilterResolvers(provider, fromCurrency, [toCurrency], out filterError);

    private List<IProviderRateValueResolver>? FilterResolvers(
        string? provider,
        CurrencyDefinition fromCurrency,
        IEnumerable<CurrencyDefinition> toCurrencies,
        out RamshaErrorResult? filterError)
    {
        filterError = null;
        IEnumerable<IProviderRateValueResolver> candidates = valueResolver.Resolvers;

        if (!string.IsNullOrWhiteSpace(provider))
        {
            var selected = candidates.FirstOrDefault(
                x => x.ProviderCode.Equals(provider, StringComparison.OrdinalIgnoreCase));
            if (selected is null)
            {
                filterError = RamshaResults.Invalid(code: CurrencyErrorCodes.UnknownProvider, arguments: [provider]);
                return null;
            }
            candidates = [selected];
        }

        if (fromCurrency.Providers.Count > 0)
        {
            var allowed = new HashSet<string>(fromCurrency.Providers, StringComparer.OrdinalIgnoreCase);
            candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
        }

        foreach (var to in toCurrencies)
        {
            if (to.Providers.Count == 0) continue;
            var allowed = new HashSet<string>(to.Providers, StringComparer.OrdinalIgnoreCase);
            candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
        }

        var list = candidates.ToList();
        if (list.Count == 0)
        {
            filterError = ResolverUnavailable(fromCurrency.Code, string.Join(", ", toCurrencies.Select(c => c.Code)), provider);
            return null;
        }

        return list;
    }


    public async Task<RamshaResult<decimal?>> ResolverAsync2(SingleExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    {
        var fromCurrency = await definitionStore.FindAsync(query.From);
        if (fromCurrency is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [query.From]);

        var toCurrency = await definitionStore.FindAsync(query.To);
        if (toCurrency is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [query.To]);

        if (string.Equals(query.From, query.To, StringComparison.OrdinalIgnoreCase))
            return 1m;

        IEnumerable<IProviderRateValueResolver> candidates = valueResolver.Resolvers;

        if (!string.IsNullOrWhiteSpace(provider))
        {
            var selected = candidates.FirstOrDefault(
                x => x.ProviderCode.Equals(provider, StringComparison.OrdinalIgnoreCase));
            if (selected is null)
                return RamshaResults.Invalid(code: CurrencyErrorCodes.UnknownProvider, arguments: [provider]);
            candidates = [selected];
        }


        if (fromCurrency.Providers.Count > 0)
        {
            var allowed = new HashSet<string>(fromCurrency.Providers, StringComparer.OrdinalIgnoreCase);
            candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
        }
        if (toCurrency.Providers.Count > 0)
        {
            var allowed = new HashSet<string>(toCurrency.Providers, StringComparer.OrdinalIgnoreCase);
            candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
        }

        var resolvers = candidates.ToList();
        if (resolvers.Count == 0)
        {
            return ResolverUnavailable(query.From, query.To, provider);
        }

        var errors = new List<string>();

        foreach (var resolver in resolvers)
        {
            var r = await resolver.ResolverAsync(query, ct);
            switch (r.Status)
            {
                case RateValueResolverStatus.Found:
                    return r.Rate.HasValue
                    ? r.Rate.Value
                    : RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderReturnedNoRate, arguments: [resolver.ProviderCode]);

                case RateValueResolverStatus.NotFound:
                    continue;

                case RateValueResolverStatus.Error:
                    errors.Add($"{resolver.ProviderCode}: {r.Error}");
                    break;
            }
        }
        LogResolverErrors(errors);
        return RamshaResults.Invalid(code: CurrencyErrorCodes.RateUnresolved, arguments: [query.From, query.To]);
    }


    public async Task<RamshaResult<IReadOnlyDictionary<string, decimal>>> ResolverAsync2(
     MultiExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    {
        var fromCurrency = await definitionStore.FindAsync(query.From);
        if (fromCurrency is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [query.From]);

        var toCurrencies = new List<CurrencyDefinition>(query.To.Count());
        foreach (var code in query.To)
        {
            var to = await definitionStore.FindAsync(code);
            if (to is null)
                return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [code]);
            toCurrencies.Add(to);
        }

        IEnumerable<IProviderRateValueResolver> candidates = valueResolver.Resolvers;

        if (!string.IsNullOrWhiteSpace(provider))
        {
            var selected = candidates.FirstOrDefault(
                x => x.ProviderCode.Equals(provider, StringComparison.OrdinalIgnoreCase));
            if (selected is null)
                return RamshaResults.Invalid(code: CurrencyErrorCodes.UnknownProvider, arguments: [provider]);
            candidates = [selected];
        }

        if (fromCurrency.Providers.Count > 0)
        {
            var allowed = new HashSet<string>(fromCurrency.Providers, StringComparer.OrdinalIgnoreCase);
            candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
        }
        foreach (var to in toCurrencies)
        {
            if (to.Providers.Count == 0)
                continue;

            var allowed = new HashSet<string>(to.Providers, StringComparer.OrdinalIgnoreCase);
            candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
        }

        var resolvers = candidates.ToList();
        if (resolvers.Count == 0)
        {
            return ResolverUnavailable(query.From, string.Join(", ", query.To), provider);
        }

        var errors = new List<string>();
        foreach (var resolver in resolvers)
        {
            var r = await resolver.ResolverAsync(query, ct);
            switch (r.Status)
            {
                case RateValueResolverStatus.Found:
                    {
                        if (r.Rates is null)
                            return RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderReturnedNoRates, arguments: [resolver.ProviderCode]);

                        var dict = new Dictionary<string, decimal>(
                            query.To.Count(), StringComparer.OrdinalIgnoreCase);

                        foreach (var code in query.To)
                        {
                            if (string.Equals(query.From, code, StringComparison.OrdinalIgnoreCase))
                            {
                                dict[code] = 1m;
                                continue;
                            }
                            if (!r.Rates.TryGetValue(code, out var rate) || rate is null)
                                return RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderRateMissing, arguments: [resolver.ProviderCode, code]);
                            dict[code] = rate.Value;
                        }
                        return dict;
                    }
                case RateValueResolverStatus.NotFound:
                    continue;
                case RateValueResolverStatus.Error:
                    errors.Add($"{resolver.ProviderCode}: {r.Error}");
                    continue;
            }
        }

        LogResolverErrors(errors);
        return RamshaResults.Invalid(code: CurrencyErrorCodes.RatesUnresolved, arguments: [query.From, string.Join(", ", query.To)]);
    }

    private static RamshaErrorResult ResolverUnavailable(string from, string to, string? provider)
        => string.IsNullOrWhiteSpace(provider)
            ? RamshaResults.Invalid(code: CurrencyErrorCodes.ResolverUnavailable, arguments: [from, to])
            : RamshaResults.Invalid(code: CurrencyErrorCodes.ResolverUnavailableForProvider, arguments: [from, to, provider]);

    private void LogResolverErrors(List<string> errors)
    {
        if (errors.Count > 0)
            logger.LogWarning("Exchange rate resolution failed: {Details}", string.Join("; ", errors));
    }

    // public async Task<RamshaResult<decimal?>> ResolverAsync(
    // SingleExchangeRateQueryParams query,
    // string? provider = null,
    // CancellationToken ct = default)
    // {
    //     var fromCurrency = await definitionStore.FindAsync(query.From);
    //     if (fromCurrency is null)
    //         return RamshaResults.Invalid($"no currency found for code {query.From}");

    //     var toCurrency = await definitionStore.FindAsync(query.To);
    //     if (toCurrency is null)
    //         return RamshaResults.Invalid($"no currency found for code {query.To}");

    //     if (string.Equals(query.From, query.To, StringComparison.OrdinalIgnoreCase))
    //         return 1m;

    //     var resolvers = FilterResolvers(provider, fromCurrency, toCurrency, out var filterError);
    //     if (resolvers is null) return RamshaResults.Invalid(message: filterError!);

    //     var errors = new List<string>();

    //     foreach (var resolver in resolvers)
    //     {

    //         var direct = await resolver.ResolverAsync(query, ct);
    //         if (direct.Status == RateValueResolverStatus.Found && direct.Rate.HasValue)
    //             return direct.Rate.Value;

    //         if (direct.Status == RateValueResolverStatus.Error)
    //         {
    //             errors.Add($"{resolver.ProviderCode}: {direct.Error}");
    //             continue;
    //         }

    //         if (resolver.PivotCurrency is { Length: > 0 } pivot)
    //         {
    //             var tri = await crossRateCalculator.GetCalculatedAsync(resolver, query, pivot, ct);
    //             if (tri.Status == RateValueResolverStatus.Found) return tri.Rate;
    //             if (tri.Status == RateValueResolverStatus.Error) errors.Add($"{resolver.ProviderCode}: {tri.Error}");
    //         }
    //     }

    //     return RamshaResults.Invalid(
    //         errors.Count > 0
    //             ? $"rate value could not be resolved for {query.From}→{query.To}: {string.Join("; ", errors)}"
    //             : $"rate value could not be resolved for {query.From}→{query.To}");
    // }


    // public async Task<RamshaResult<IReadOnlyDictionary<string, decimal>>> ResolverAsync(
    //  MultiExchangeRateQueryParams query,
    //  string? provider = null,
    //  CancellationToken ct = default)
    // {
    //     var fromCurrency = await definitionStore.FindAsync(query.From);
    //     if (fromCurrency is null)
    //         return RamshaResults.Invalid($"no currency found for code {query.From}");

    //     var toCurrencies = new List<CurrencyDefinition>(query.To.Count());
    //     foreach (var code in query.To)
    //     {
    //         var to = await definitionStore.FindAsync(code);
    //         if (to is null)
    //             return RamshaResults.Invalid($"no currency found for code {code}");
    //         toCurrencies.Add(to);
    //     }

    //     var resolvers = FilterResolvers(provider, fromCurrency, toCurrencies, out var filterError);
    //     if (resolvers is null)
    //         return RamshaResults.Invalid(message: filterError!);

    //     var errors = new List<string>();

    //     foreach (var resolver in resolvers)
    //     {
    //         var direct = await resolver.ResolverAsync(query, ct);

    //         var result = new Dictionary<string, decimal>(query.To.Count(), StringComparer.OrdinalIgnoreCase);
    //         var missing = new List<string>();

    //         foreach (var code in query.To)
    //         {
    //             if (string.Equals(query.From, code, StringComparison.OrdinalIgnoreCase))
    //             {
    //                 result[code] = 1m;
    //                 continue;
    //             }

    //             if (direct.Status == RateValueResolverStatus.Found
    //                 && direct.Rates is not null
    //                 && direct.Rates.TryGetValue(code, out var r)
    //                 && r.HasValue)
    //             {
    //                 result[code] = r.Value;
    //             }
    //             else
    //             {
    //                 missing.Add(code);
    //             }
    //         }

    //         if (direct.Status == RateValueResolverStatus.Error)
    //             errors.Add($"{resolver.ProviderCode}: {direct.Error}");

    //         if (missing.Count == 0)
    //             return result;

    //         if (string.IsNullOrWhiteSpace(resolver.PivotCurrency))
    //             continue;

    //         var triangulated = await crossRateCalculator.GetCalculatedAsync(
    //             resolver, resolver.PivotCurrency, query, missing, ct);

    //         if (triangulated.Status == RateValueResolverStatus.Error && triangulated.Error is not null)
    //             errors.Add($"{resolver.ProviderCode}: {triangulated.Error}");

    //         if (triangulated.Status == RateValueResolverStatus.Found && triangulated.Rates is not null)
    //         {
    //             foreach (var (code, rate) in triangulated.Rates)
    //             {
    //                 if (rate.HasValue)
    //                     result[code] = rate.Value;
    //             }

    //             missing = query.To
    //                 .Where(c => !result.ContainsKey(c))
    //                 .ToList();

    //             if (missing.Count == 0)
    //                 return result;
    //         }

    //         errors.Add($"{resolver.ProviderCode}: unresolved {string.Join(",", missing)}");
    //     }

    //     return RamshaResults.Invalid(
    //         errors.Count > 0
    //             ? $"rate values could not be resolved for {query.From}→[{string.Join(",", query.To)}]: {string.Join("; ", errors)}"
    //             : $"rate values could not be resolved for {query.From}→[{string.Join(",", query.To)}]");
    // }

    // private List<IProviderRateValueResolver>? FilterResolvers(
    // string? provider,
    // CurrencyDefinition fromCurrency,
    // CurrencyDefinition toCurrency,
    // out string? errorMessage)
    // => FilterResolvers(provider, fromCurrency, [toCurrency], out errorMessage);

    // private List<IProviderRateValueResolver>? FilterResolvers(
    //     string? provider,
    //     CurrencyDefinition fromCurrency,
    //     IEnumerable<CurrencyDefinition> toCurrencies,
    //     out string? errorMessage)
    // {
    //     errorMessage = null;
    //     IEnumerable<IProviderRateValueResolver> candidates = valueResolver.Resolvers;

    //     if (!string.IsNullOrWhiteSpace(provider))
    //     {
    //         var selected = candidates.FirstOrDefault(
    //             x => x.ProviderCode.Equals(provider, StringComparison.OrdinalIgnoreCase));
    //         if (selected is null)
    //         {
    //             errorMessage = $"Unknown rate provider '{provider}'";
    //             return null;
    //         }
    //         candidates = [selected];
    //     }

    //     if (fromCurrency.Providers.Count > 0)
    //     {
    //         var allowed = new HashSet<string>(fromCurrency.Providers, StringComparer.OrdinalIgnoreCase);
    //         candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
    //     }

    //     foreach (var to in toCurrencies)
    //     {
    //         if (to.Providers.Count == 0) continue;
    //         var allowed = new HashSet<string>(to.Providers, StringComparer.OrdinalIgnoreCase);
    //         candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
    //     }

    //     var list = candidates.ToList();
    //     if (list.Count == 0)
    //     {
    //         errorMessage =
    //             $"No rate resolver available for {fromCurrency.Code}→[{(toCurrencies as IEnumerable<CurrencyDefinition> ?? [fromCurrency])}]" +
    //             (provider is null ? "" : $" via provider '{provider}'");
    //         return null;
    //     }

    //     return list;
    // }


    // public async Task<RamshaResult<decimal?>> ResolverAsync2(SingleExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    // {
    //     var fromCurrency = await definitionStore.FindAsync(query.From);
    //     if (fromCurrency is null)
    //         return RamshaResults.Invalid($"no currency found for code {query.From}");

    //     var toCurrency = await definitionStore.FindAsync(query.To);
    //     if (toCurrency is null)
    //         return RamshaResults.Invalid($"no currency found for code {query.To}");

    //     if (string.Equals(query.From, query.To, StringComparison.OrdinalIgnoreCase))
    //         return 1m;

    //     IEnumerable<IProviderRateValueResolver> candidates = valueResolver.Resolvers;

    //     if (!string.IsNullOrWhiteSpace(provider))
    //     {
    //         var selected = candidates.FirstOrDefault(
    //             x => x.ProviderCode.Equals(provider, StringComparison.OrdinalIgnoreCase));
    //         if (selected is null)
    //             return RamshaResults.Invalid($"Unknown rate provider '{provider}'");
    //         candidates = [selected];
    //     }


    //     if (fromCurrency.Providers.Count > 0)
    //     {
    //         var allowed = new HashSet<string>(fromCurrency.Providers, StringComparer.OrdinalIgnoreCase);
    //         candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
    //     }
    //     if (toCurrency.Providers.Count > 0)
    //     {
    //         var allowed = new HashSet<string>(toCurrency.Providers, StringComparer.OrdinalIgnoreCase);
    //         candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
    //     }

    //     var resolvers = candidates.ToList();
    //     if (resolvers.Count == 0)
    //     {
    //         return RamshaResults.Invalid(
    //             $"No rate resolver available for {query.From}→{query.To}" +
    //             (provider is null ? "" : $" via provider '{provider}'") +
    //             $" (currency-providers: from=[{string.Join(",", fromCurrency.Providers)}], " +
    //             $"to=[{string.Join(",", toCurrency.Providers)}])");
    //     }

    //     var errors = new List<string>();

    //     foreach (var resolver in resolvers)
    //     {
    //         var r = await resolver.ResolverAsync(query, ct);
    //         switch (r.Status)
    //         {
    //             case RateValueResolverStatus.Found:
    //                 return r.Rate.HasValue
    //                 ? r.Rate.Value
    //                 : RamshaResults.Invalid(message: "resolver reported Found but returned no rate");

    //             case RateValueResolverStatus.NotFound:
    //                 continue;

    //             case RateValueResolverStatus.Error:
    //                 errors.Add($"{resolver.ProviderCode}: {r.Error}");
    //                 break;
    //         }
    //     }
    //     return RamshaResults.Invalid(message:
    // errors.Count > 0
    //     ? $"rate value could not be resolved for {query.From}→{query.To}: {string.Join("; ", errors)}"
    //     : $"rate value could not be resolved for {query.From}→{query.To}");
    // }


    // public async Task<RamshaResult<IReadOnlyDictionary<string, decimal>>> ResolverAsync2(
    //  MultiExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    // {
    //     var fromCurrency = await definitionStore.FindAsync(query.From);
    //     if (fromCurrency is null)
    //         return RamshaResults.Invalid($"no currency found for code {query.From}");

    //     var toCurrencies = new List<CurrencyDefinition>(query.To.Count());
    //     foreach (var code in query.To)
    //     {
    //         var to = await definitionStore.FindAsync(code);
    //         if (to is null)
    //             return RamshaResults.Invalid($"no currency found for code {code}");
    //         toCurrencies.Add(to);
    //     }

    //     IEnumerable<IProviderRateValueResolver> candidates = valueResolver.Resolvers;

    //     if (!string.IsNullOrWhiteSpace(provider))
    //     {
    //         var selected = candidates.FirstOrDefault(
    //             x => x.ProviderCode.Equals(provider, StringComparison.OrdinalIgnoreCase));
    //         if (selected is null)
    //             return RamshaResults.Invalid($"Unknown rate provider '{provider}'");
    //         candidates = [selected];
    //     }

    //     if (fromCurrency.Providers.Count > 0)
    //     {
    //         var allowed = new HashSet<string>(fromCurrency.Providers, StringComparer.OrdinalIgnoreCase);
    //         candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
    //     }
    //     foreach (var to in toCurrencies)
    //     {
    //         if (to.Providers.Count == 0)
    //             continue;

    //         var allowed = new HashSet<string>(to.Providers, StringComparer.OrdinalIgnoreCase);
    //         candidates = candidates.Where(p => allowed.Contains(p.ProviderCode));
    //     }

    //     var resolvers = candidates.ToList();
    //     if (resolvers.Count == 0)
    //     {
    //         return RamshaResults.Invalid(
    //             $"No rate resolver available for {query.From}→[{string.Join(",", query.To)}]" +
    //             (provider is null ? "" : $" via provider '{provider}'"));
    //     }

    //     var errors = new List<string>();
    //     foreach (var resolver in resolvers)
    //     {
    //         var r = await resolver.ResolverAsync(query, ct);
    //         switch (r.Status)
    //         {
    //             case RateValueResolverStatus.Found:
    //                 {
    //                     if (r.Rates is null)
    //                         return RamshaResults.Invalid(
    //                             $"provider '{resolver.ProviderCode}' reported Found but returned no rates");

    //                     var dict = new Dictionary<string, decimal>(
    //                         query.To.Count(), StringComparer.OrdinalIgnoreCase);

    //                     foreach (var code in query.To)
    //                     {
    //                         if (string.Equals(query.From, code, StringComparison.OrdinalIgnoreCase))
    //                         {
    //                             dict[code] = 1m;
    //                             continue;
    //                         }
    //                         if (!r.Rates.TryGetValue(code, out var rate) || rate is null)
    //                             return RamshaResults.Invalid(
    //                                 $"provider '{resolver.ProviderCode}' returned Found but missing rate for {code}");
    //                         dict[code] = rate.Value;
    //                     }
    //                     return dict;
    //                 }
    //             case RateValueResolverStatus.NotFound:
    //                 continue;
    //             case RateValueResolverStatus.Error:
    //                 errors.Add($"{resolver.ProviderCode}: {r.Error}");
    //                 continue;
    //         }
    //     }

    //     return RamshaResults.Invalid(
    //         errors.Count > 0
    //             ? $"rate values could not be resolved for {query.From}→[{string.Join(",", query.To)}]: {string.Join("; ", errors)}"
    //             : $"rate values could not be resolved for {query.From}→[{string.Join(",", query.To)}]");
    // }
}
