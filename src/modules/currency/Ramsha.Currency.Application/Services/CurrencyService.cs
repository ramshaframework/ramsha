using Ramsha;
using Ramsha.Common.Application;
using Ramsha.Common.Domain;
using Microsoft.Extensions.Options;
using Ramsha.Currency.Domain;
using Ramsha.Currency.Shared;
using Ramsha.Currency.Contracts;
using Contracts = Ramsha.Currency.Contracts;

namespace Ramsha.Currency.Application;

public class CurrencyService(
    IRepository<Currency, CurrencyCode> repo,
    IRepository<BaseCurrencySetting, Guid> functionalSettingRepo,
    IOptions<CurrencyOptions> options

) : RamshaService, ICurrencyService
{
    public async Task<IRamshaResult> ActivateAsync(string code, CancellationToken cancellationToken = default)
    {
        var id = new CurrencyCode(code);
        var currency = await repo.FindAsync(id);
        if (currency is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [code]);
        }

        currency.Activate();

        return Success();
    }

    public async Task<IRamshaResult> DeactivateAsync(string code, CancellationToken cancellationToken = default)
    {
        var id = new CurrencyCode(code);

        var currency = await repo.FindAsync(id);
        if (currency is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [code]);
        }

        currency.Deactivate();

        return Success();
    }

    public async Task<RamshaResult<CurrencyDto>> GetAsync(string code, CancellationToken cancellationToken = default)
    {
        var id = new CurrencyCode(code);

        var currency = await repo.ReadOnlyAsync(id);
        if (currency is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [code]);
        }

        return currency.ToDto();
    }

    public Task<PagedResult<CurrencyDto>> GetPagedAsync(PaginationParams paginationParams, CancellationToken cancellationToken = default)
    {
        return repo
        .GetPagedAsync(paginationParams, mapping: c => c.ToDto());
    }

    public async Task<IRamshaResult> UpdateAsync(string code, UpdateCurrencyInput input, CancellationToken cancellationToken = default)
    {
        var id = new CurrencyCode(code);

        var currency = await repo.ReadOnlyAsync(id);
        if (currency is null)
        {
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [code]);
        }

        currency.Update(input.DisplayName, input.Symbol, input.DecimalPlaces);
        if (input.RateProviders is not null && input.RateProviders.Count > 0)
        {
            currency.SetProviders(input.RateProviders);
        }

        return Success();
    }


    //
    public async Task<RamshaResult<BaseCurrencySettingDto>> SetBaseCurrencyAsync(
       SetBaseCurrencyInput input,
       CancellationToken cancellationToken = default)
    {
        var id = new CurrencyCode(input.CurrencyCode);

        var currency = await repo.ReadOnlyAsync(id, cancellationToken: cancellationToken);
        if (currency is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.CurrencyNotFound, arguments: [input.CurrencyCode]);

        var current = await functionalSettingRepo.FindAsync(
            x => x.OwnerId == input.OwnerId && x.EffectiveToUtc == null,
            cancellationToken: cancellationToken);

        if (current is not null && current.Code == id)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.BaseCurrencyAlreadySet, arguments: [input.CurrencyCode]);

        if (current is not null)
        {
            current.Terminate(DateTime.UtcNow, notes: input.Notes);
            // await functionalSettingRepo.UpdateAsync(current, true, cancellationToken);
        }

        // create the new one
        var setting = BaseCurrencySetting.Create(
            input.OwnerId,
            id,
            input.Notes);

        await functionalSettingRepo.AddAsync(setting, true, cancellationToken: cancellationToken);

        return setting.ToDto();
    }

    public async Task<RamshaResult<BaseCurrencySettingDto>> GetCurrentBaseCurrencyAsync(
        Guid? ownerId,
        CancellationToken cancellationToken = default)
    {
        var setting = await functionalSettingRepo.FindAsync(
            x => x.OwnerId == ownerId && x.EffectiveToUtc == null,
            cancellationToken: cancellationToken);

        if (setting is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.BaseCurrencyNotFound, arguments: [ownerId]);

        return setting.ToDto();
    }

    public async Task<RamshaResult<string>> GetCurrentBaseCurrencyCodeOrDefaultAsync(
    Guid? ownerId,
    CancellationToken cancellationToken = default)
    {
        var setting = await functionalSettingRepo.FindAsync(
            x => x.OwnerId == ownerId && x.EffectiveToUtc == null,
            cancellationToken: cancellationToken);

        if (setting is null)
        {
            setting = await functionalSettingRepo.FindAsync(
            x => x.OwnerId == null && x.EffectiveToUtc == null,
            cancellationToken: cancellationToken);
        }

        return setting?.Code.Value ?? options.Value.DefaultBaseCurrency;
    }

    public async Task<IReadOnlyList<BaseCurrencySettingDto>> GetBaseCurrencyHistoryAsync(
        Guid? ownerId,
        CancellationToken cancellationToken = default)
    {
        var history = await functionalSettingRepo.ReadOnlyListAsync(
            specBuilder: q => q.Where(x => x.OwnerId == ownerId)
                               .OrderByDescending(x => x.EffectiveFromUtc),
            cancellationToken: cancellationToken);

        return history.Select(s => s.ToDto()).ToList();
    }

    public async Task<RamshaResult<BaseCurrencySettingDto>> GetBaseCurrencyAtAsync(
        Guid? ownerId,
        DateTime atUtc,
        CancellationToken cancellationToken = default)
    {
        var setting = await functionalSettingRepo.FindAsync(
            x => x.OwnerId == ownerId
              && x.EffectiveFromUtc <= atUtc
              && (x.EffectiveToUtc == null || x.EffectiveToUtc > atUtc),
            cancellationToken: cancellationToken);

        if (setting is null)
            return RamshaResults.Invalid(code: CurrencyErrorCodes.BaseCurrencyNotFoundAt, arguments: [ownerId, atUtc]);

        return setting.ToDto();
    }
}
