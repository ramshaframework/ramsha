using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class DefaultCrossRateCalculator : ICrossRateCalculator
{
    public async Task<SingleRateValueResolverResult> GetCalculatedAsync(
        IProviderRateValueResolver resolver,
        SingleExchangeRateQueryParams query,
        string pivotCurrency,
        CancellationToken ct = default)
    {
        //  from == to 
        if (string.Equals(query.From, query.To, StringComparison.OrdinalIgnoreCase))
            return new SingleRateValueResolverResult(RateValueResolverStatus.Found, 1m);

        //  from == pivot 
        if (string.Equals(query.From, pivotCurrency, StringComparison.OrdinalIgnoreCase))
            return await SafeResolveAsync(
                resolver, pivotCurrency, query.To, query.OnDate, query.RateType, ct);

        // to == pivot 
        if (string.Equals(query.To, pivotCurrency, StringComparison.OrdinalIgnoreCase))
        {
            var pivotToFrom = await SafeResolveAsync(
                resolver, pivotCurrency, query.From, query.OnDate, query.RateType, ct);

            if (pivotToFrom.Status != RateValueResolverStatus.Found)
                return pivotToFrom;

            if (pivotToFrom.Rate!.Value == 0m)
                return new SingleRateValueResolverResult(
                    RateValueResolverStatus.Error,
                    Error: $"pivot rate {pivotCurrency}->{query.From} is zero; cannot invert");

            return new SingleRateValueResolverResult(
                RateValueResolverStatus.Found, 1m / pivotToFrom.Rate.Value);
        }

        //two-leg triangulation
        var p2f = await SafeResolveAsync(
            resolver, pivotCurrency, query.From, query.OnDate, query.RateType, ct);
        if (p2f.Status != RateValueResolverStatus.Found)
            return p2f;

        if (p2f.Rate!.Value == 0m)
            return new SingleRateValueResolverResult(
                RateValueResolverStatus.Error,
                Error: $"pivot rate {pivotCurrency}->{query.From} is zero; cannot invert");

        var p2t = await SafeResolveAsync(
            resolver, pivotCurrency, query.To, query.OnDate, query.RateType, ct);
        if (p2t.Status != RateValueResolverStatus.Found)
            return p2t;

        return new SingleRateValueResolverResult(
            RateValueResolverStatus.Found, p2t.Rate!.Value / p2f.Rate.Value);
    }


    public async Task<MultiRateValueResolverResult> GetCalculatedAsync(
        IProviderRateValueResolver resolver,
        string pivotCurrency,
        MultiExchangeRateQueryParams query,
        IReadOnlyCollection<string> missingCodes,
        CancellationToken ct = default)
    {
        //  from == pivot , fetch each target directly 
        if (string.Equals(query.From, pivotCurrency, StringComparison.OrdinalIgnoreCase))
            return await CalculateFromPivotAsync(
                resolver, pivotCurrency, query, missingCodes, ct);

        //  from != pivot , fetch pivotToFrom once then legs 
        var pivotToFrom = await SafeResolveAsync(
            resolver, pivotCurrency, query.From, query.OnDate, query.RateType, ct);

        if (pivotToFrom.Status == RateValueResolverStatus.Error)
            return new MultiRateValueResolverResult(
                RateValueResolverStatus.Error, Error: pivotToFrom.Error);

        if (pivotToFrom.Status != RateValueResolverStatus.Found || !pivotToFrom.Rate.HasValue)
            return new MultiRateValueResolverResult(RateValueResolverStatus.NotFound);

        if (pivotToFrom.Rate.Value == 0m)
            return new MultiRateValueResolverResult(
                RateValueResolverStatus.Error,
                Error: $"pivot rate {pivotCurrency}->{query.From} is zero; cannot invert");

        return await CalculateAgainstPivotAsync(
            resolver, pivotCurrency, query, missingCodes, pivotToFrom.Rate.Value, ct);
    }

    private async Task<MultiRateValueResolverResult> CalculateFromPivotAsync(
        IProviderRateValueResolver resolver,
        string pivotCurrency,
        MultiExchangeRateQueryParams query,
        IReadOnlyCollection<string> missingCodes,
        CancellationToken ct)
    {
        var derived = new Dictionary<string, decimal?>(missingCodes.Count, StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        foreach (var code in missingCodes)
        {
            if (string.Equals(code, pivotCurrency, StringComparison.OrdinalIgnoreCase))
            {
                derived[code] = 1m;
                continue;
            }

            var r = await SafeResolveAsync(
                resolver, pivotCurrency, code, query.OnDate, query.RateType, ct);

            switch (r.Status)
            {
                case RateValueResolverStatus.Found when r.Rate.HasValue:
                    derived[code] = r.Rate.Value;
                    break;

                case RateValueResolverStatus.Error:
                    errors.Add($"{pivotCurrency}->{code}: {r.Error}");
                    break;
            }
        }

        return BuildMultiResult(derived, errors);
    }

    private async Task<MultiRateValueResolverResult> CalculateAgainstPivotAsync(
        IProviderRateValueResolver resolver,
        string pivotCurrency,
        MultiExchangeRateQueryParams query,
        IReadOnlyCollection<string> missingCodes,
        decimal pivotToFrom,
        CancellationToken ct)
    {
        var derived = new Dictionary<string, decimal?>(missingCodes.Count, StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        foreach (var code in missingCodes)
        {
            if (string.Equals(code, query.From, StringComparison.OrdinalIgnoreCase))
            {
                derived[code] = 1m;
                continue;
            }

            if (string.Equals(code, pivotCurrency, StringComparison.OrdinalIgnoreCase))
            {
                derived[code] = 1m / pivotToFrom;
                continue;
            }

            var pivotToTarget = await SafeResolveAsync(
                resolver, pivotCurrency, code, query.OnDate, query.RateType, ct);

            switch (pivotToTarget.Status)
            {
                case RateValueResolverStatus.Found when pivotToTarget.Rate.HasValue:
                    derived[code] = pivotToTarget.Rate.Value / pivotToFrom;
                    break;

                case RateValueResolverStatus.Error:
                    errors.Add($"{pivotCurrency}->{code}: {pivotToTarget.Error}");
                    break;
            }
        }

        return BuildMultiResult(derived, errors);
    }


    private static async Task<SingleRateValueResolverResult> SafeResolveAsync(
        IProviderRateValueResolver resolver,
        string from,
        string to,
        DateOnly? onDate,
        RateType rateType,
        CancellationToken ct)
    {
        try
        {
            return await resolver.ResolverAsync(
                new SingleExchangeRateQueryParams(from, to, onDate, rateType), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new SingleRateValueResolverResult(
                RateValueResolverStatus.Error, Error: ex.Message);
        }
    }

    private static MultiRateValueResolverResult BuildMultiResult(
        Dictionary<string, decimal?> derived,
        List<string> errors)
    {
        if (derived.Count == 0 && errors.Count == 0)
            return new MultiRateValueResolverResult(RateValueResolverStatus.NotFound);

        if (derived.Count == 0 && errors.Count > 0)
            return new MultiRateValueResolverResult(
                RateValueResolverStatus.Error,
                Error: string.Join("; ", errors));

        return new MultiRateValueResolverResult(
            RateValueResolverStatus.Found,
            derived,
            errors.Count > 0 ? string.Join("; ", errors) : null);
    }
}
