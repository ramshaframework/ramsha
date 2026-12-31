using Microsoft.Extensions.Logging;
using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;


public class ExchangeRateStore(
    IRepository<ExchangeRate> rateRepo,
    IRepository<ExchangeRateProvider> providerRepo
    ) : IExchangeRateStore
{
    public async Task<RamshaResult<bool>> AddAsync(AddExchangeRateInput input, string provider, CancellationToken ct = default)
    {
        var existProvider = await providerRepo.FindAsync(x => x.Code == provider);
        if (existProvider is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderNotFound, arguments: [provider]);
        }

        var from = new CurrencyCode(input.From);
        var to = new CurrencyCode(input.To);

        var exists = await rateRepo.AnyAsync(
                    r => r.Provider == provider
                      && r.From == from
                      && r.To == to
                      && r.RateType == input.RateType
                      && r.EffectiveDate == input.EffectiveDate,
                    ct);

        if (exists) return false;


        var newRate = ExchangeRate.Create(
        provider,
        from,
        to,
        input.Rate,
        input.EffectiveDate,
        input.RateType
        );

        await rateRepo.AddAsync(newRate, cancellationToken: ct);

        return true;
    }

    public async Task<RamshaResult<ExchangeRatesAddedInfo>> AddAsync(IEnumerable<AddExchangeRateInput> inputs, string provider, CancellationToken ct = default)
    {
        var existProvider = await providerRepo.FindAsync(x => x.Code == provider);
        if (existProvider is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderNotFound, arguments: [provider]);
        }


        int inserted = 0, skipped = 0;
        foreach (var input in inputs)
        {
            var from = new CurrencyCode(input.From);
            var to = new CurrencyCode(input.To);
            // skip if identical already exists
            var exists = await rateRepo.AnyAsync(
                r => r.Provider == provider
                  && r.From == from
                  && r.To == to
                  && r.RateType == input.RateType
                  && r.EffectiveDate == input.EffectiveDate,
                ct);

            if (exists) { skipped++; continue; }

            var newRate = ExchangeRate.Create(
            provider,
            from,
            to,
            input.Rate,
            input.EffectiveDate,
            input.RateType
            );

            await rateRepo.AddAsync(newRate, cancellationToken: ct);
            inserted++;
        }

        return new ExchangeRatesAddedInfo(inserted, skipped);
    }

    public async Task<decimal?> GetRateAsync(SingleExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    {
        var from = new CurrencyCode(query.From);
        var to = new CurrencyCode(query.To);
        var rate = await rateRepo.ReadOnlyAsync(specBuilder: s =>
        {
            s = s.Where(x =>
            x.From == from
            && x.To == to
            && x.RateType == query.RateType);

            if (provider is not null)
                s = s.Where(x => x.Provider == provider);

            if (query.OnDate.HasValue)
            {
                s = s.Where(x => x.EffectiveDate == query.OnDate.Value);
            }

            s = s.OrderByDescending(x => x.EffectiveDate);
        }, ct);

        return rate?.Rate;
    }

    public async Task<IReadOnlyDictionary<string, decimal?>> GetRatesAsync(MultiExchangeRateQueryParams query, string? provider = null, CancellationToken ct = default)
    {
        var targets = query.To
       .Where(t => !string.IsNullOrWhiteSpace(t))
       .Select(t => t.Trim().ToUpperInvariant())
       .Distinct()
       .ToArray();

        if (targets.Length == 0)
            return new Dictionary<string, decimal?>();


        var from = new CurrencyCode(query.From);
        var targetsCodes = targets.Select(x => new CurrencyCode(x)).ToList();
        var rows = await rateRepo.ReadOnlyListAsync(specBuilder: s =>
        {
            s = s.Where(x =>
                x.From == from
                && targetsCodes.Contains(x.To)
                && x.RateType == query.RateType);

            if (provider is not null)
                s = s.Where(x => x.Provider == provider);

            if (query.OnDate.HasValue)
                s = s.Where(x => x.EffectiveDate == query.OnDate.Value);

            s = s.OrderByDescending(x => x.EffectiveDate);
        }, ct);

        //  latest row per target 
        var latestByTarget = rows
            .GroupBy(r => r.To)
            .ToDictionary(g => g.Key, g => g.First().Rate);

        var result = new Dictionary<string, decimal?>(targets.Length, StringComparer.OrdinalIgnoreCase);
        foreach (var target in targetsCodes)
            result[target.Value] = latestByTarget.TryGetValue(target, out var rate) ? rate : null;

        return result;

    }
}
