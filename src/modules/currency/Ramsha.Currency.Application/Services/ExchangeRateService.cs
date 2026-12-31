using Microsoft.Extensions.Options;
using Ramsha;
using Ramsha.Common.Application;
using Ramsha.Common.Domain;
using Ramsha.Currency.Domain;
using Ramsha.Currency.Shared;
using Ramsha.Currency.Contracts;
using Contracts = Ramsha.Currency.Contracts;

namespace Ramsha.Currency.Application;

public class ExchangeRateService(
    IRepository<ExchangeRateProvider, Guid> providerRepo,
    IRepository<ExchangeRate, Guid> repo,
    IExchangeRateResolver rateResolver,
    IRepository<BaseCurrencySetting> baseRepo,
    IOptions<CurrencyOptions> options

)
: RamshaService, IExchangeRateService
{
    public async Task<IRamshaResult> ActivateProviderAsync(string code, CancellationToken cancellationToken = default)
    {
        var provider = await providerRepo.FindAsync(x => x.Code == code, cancellationToken: cancellationToken);
        if (provider is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderNotFound, arguments: [code]);
        }

        provider.Activate();

        return Success();
    }

    public async Task<RamshaResult<ExchangeRateDto>> AddAsync(Contracts.AddExchangeRateInput input, CancellationToken cancellationToken = default)
    {
        var provider = await providerRepo.FindAsync(x => x.Code == input.Provider, cancellationToken: cancellationToken);
        if (provider is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderNotFound, arguments: [input.Provider]);
        }

        if (provider.Method != RateProviderMethod.Manual)
        {
            return Invalid(code: CurrencyErrorCodes.ManualProviderRequired);
        }

        var from = new CurrencyCode(input.From);
        var to = new CurrencyCode(input.To);

        var exist = await repo.AnyAsync(
            r => r.Provider == input.Provider
              && r.From == from
              && r.To == to
              && r.RateType == input.RateType
              && r.EffectiveDate == input.EffectiveDate,
            cancellationToken);

        if (exist)
        {
            return Invalid(code: CurrencyErrorCodes.DuplicateRate);
        }

        var newRate = ExchangeRate.Create(
        input.Provider,
        from,
        to,
        input.Rate,
        input.EffectiveDate,
        input.RateType
        );

        await repo.AddAsync(newRate, cancellationToken: cancellationToken);

        return newRate.ToDto();
    }

    public async Task<IRamshaResult> DeactivateProviderAsync(string code, CancellationToken cancellationToken = default)
    {
        var provider = await providerRepo.FindAsync(x => x.Code == code, cancellationToken: cancellationToken);
        if (provider is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.ProviderNotFound, arguments: [code]);
        }

        provider.Deactivate();

        return Success();
    }

    public async Task<RamshaResult<ExchangeRateDto>> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var rate = await repo.FindAsync(id, cancellationToken: cancellationToken);
        if (rate is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.RateNotFound, arguments: [id]);
        }

        return rate.ToDto();
    }

    public Task<PagedResult<ExchangeRateDto>> GetPagedAsync(PaginationParams paginationParams, CancellationToken cancellationToken = default)
    {
        return repo
        .GetPagedAsync(paginationParams, mapping: r => r.ToDto());
    }

    public async Task<IReadOnlyList<RateProviderDto>> GetProvidersAsync(CancellationToken cancellationToken = default)
    {
        return await providerRepo.ReadOnlyListAsync<RateProviderDto>(specBuilder: query =>
        {
            query.Select(x => x.ToDto());
        });
    }

    public async Task<RamshaResult<SingleRateValueDto>> GetRateAsync(GetRateQuery query, Guid? ownerId = null, CancellationToken cancellationToken = default)
    {
        var from = query.From;
        if (from is null)
        {
            var baseCurrency = await baseRepo.ReadOnlyAsync(x => x.OwnerId == ownerId && x.EffectiveToUtc == null);
            from = baseCurrency?.Code.Value ?? options.Value.DefaultBaseCurrency;
        }
        var result = await rateResolver.ResolverAsync(
            new SingleExchangeRateQueryParams(from, query.To, query.OnDate, query.RateType)
            , query.Provider, cancellationToken);
        if (!result.Succeeded)
        {
            return result.Error;
        }
        return new SingleRateValueDto(from, query.To, result.Value);
    }

    public async Task<RamshaResult<MultiRateValueDto>> GetRatesAsync(GetRateQuery query, Guid? ownerId = null, CancellationToken cancellationToken = default)
    {
        var from = query.From;
        if (from is null)
        {
            var baseCurrency = await baseRepo.ReadOnlyAsync(x => x.OwnerId == ownerId && x.EffectiveToUtc == null);
            from = baseCurrency?.Code.Value ?? options.Value.DefaultBaseCurrency;
        }
        var targets = query.To.Split(",");
        var result = await rateResolver.ResolverAsync(
            new MultiExchangeRateQueryParams(from, targets),
         query.Provider, cancellationToken);
        if (!result.Succeeded)
        {
            return result.Error;
        }
        return new MultiRateValueDto(from, targets, result.Value!);
    }
}
