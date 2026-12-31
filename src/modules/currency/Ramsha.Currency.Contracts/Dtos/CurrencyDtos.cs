using Ramsha;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Contracts;


public sealed record SetBaseCurrencyInput(
    Guid? OwnerId,
    string CurrencyCode,
    string? Notes = null,
    string? CreatedBy = null);

public sealed record BaseCurrencySettingDto(
    Guid Id,
    Guid? OwnerId,
    string CurrencyCode,
    DateTime EffectiveFromUtc,
    DateTime? EffectiveToUtc,
    bool IsCurrent,
    string? Notes);


public record CurrencyDto(
 string Code,
 string DisplayName,
 string? Symbol,
  int DecimalPlaces,
 List<string> RateProviders,
 CurrencyStatus Status,
 bool IsFunctionalCandidate
);

public record UpdateCurrencyInput(
 string DisplayName,
 string? Symbol,
 int DecimalPlaces,
 List<string>? RateProviders
);
