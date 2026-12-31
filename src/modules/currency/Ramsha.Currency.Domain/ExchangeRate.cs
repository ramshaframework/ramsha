using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public sealed class ExchangeRate : AggregateRoot<Guid>, IEntityCreation
{
    private ExchangeRate() { }

    private ExchangeRate(
        Guid id,
        string provider,
        CurrencyCode fromCurrencyCode,
        CurrencyCode toCurrencyCode,
        decimal rate,
        DateOnly effectiveDate,
        RateType rateType,
        string? notes)
    {
        Id = id;
        From = fromCurrencyCode;
        To = toCurrencyCode;
        Rate = rate;
        EffectiveDate = effectiveDate;
        RateType = rateType;
        Provider = provider;
        Notes = notes;
    }

    public CurrencyCode From { get; private set; }
    public CurrencyCode To { get; private set; }
    public decimal Rate { get; private set; }
    public DateOnly EffectiveDate { get; private set; }
    public RateType RateType { get; private set; }
    public string Provider { get; private set; }
    public string? Notes { get; private set; }
    public string? CreatedBy { get; set; }
    public DateTime CreationDate { get; set; }

    public static ExchangeRate Create(
        string provider,
        CurrencyCode fromCurrencyCode,
        CurrencyCode toCurrencyCode,
        decimal rate,
        DateOnly effectiveDate,
        RateType rateType = RateType.Spot,
        string? notes = null,
        string? createdBy = null)
    {
        if (fromCurrencyCode == toCurrencyCode)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.DifferentCurrenciesRequired);
        if (rate <= 0)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.PositiveRateRequired);

        return new ExchangeRate(
            Guid.NewGuid(),
            provider,
            fromCurrencyCode,
            toCurrencyCode,
            rate,
            effectiveDate,
            rateType,
            notes?.Trim())
        {
            CreatedBy = createdBy
        };
    }
}
