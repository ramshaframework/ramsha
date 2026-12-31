using Ramsha;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Contracts;

public interface ICurrencyService
{
    Task<RamshaResult<CurrencyDto>> GetAsync(string code, CancellationToken cancellationToken = default);
    Task<PagedResult<CurrencyDto>> GetPagedAsync(PaginationParams paginationParams, CancellationToken cancellationToken = default);
    Task<IRamshaResult> UpdateAsync(string code, UpdateCurrencyInput input, CancellationToken cancellationToken = default);

    Task<IRamshaResult> ActivateAsync(string code, CancellationToken cancellationToken = default);
    Task<IRamshaResult> DeactivateAsync(string code, CancellationToken cancellationToken = default);

    Task<RamshaResult<BaseCurrencySettingDto>> SetBaseCurrencyAsync(SetBaseCurrencyInput input, CancellationToken cancellationToken = default);
    Task<RamshaResult<BaseCurrencySettingDto>> GetCurrentBaseCurrencyAsync(Guid? ownerId, CancellationToken cancellationToken = default);
    Task<RamshaResult<string>> GetCurrentBaseCurrencyCodeOrDefaultAsync(
    Guid? ownerId,
    CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BaseCurrencySettingDto>> GetBaseCurrencyHistoryAsync(Guid? ownerId, CancellationToken cancellationToken = default);
    Task<RamshaResult<BaseCurrencySettingDto>> GetBaseCurrencyAtAsync(Guid? ownerId, DateTime atUtc, CancellationToken cancellationToken = default);


}
