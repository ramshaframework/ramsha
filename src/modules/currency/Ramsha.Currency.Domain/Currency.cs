using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public sealed class Currency : AggregateRoot<CurrencyCode>, IEntityCreation
{
    private Currency() { }

    private Currency(
        CurrencyCode code,
        string displayName,
        string? symbol,
        int decimalPlaces,
        CurrencyStatus status,
        bool isFunctionalCandidate)
    {
        Id = code;
        DisplayName = displayName;
        Symbol = symbol;
        DecimalPlaces = decimalPlaces;
        Status = status;
        IsFunctionalCandidate = isFunctionalCandidate;
    }

    public string RateProviders { get; private set; }

    public string DisplayName { get; private set; } = null!;
    public string? Symbol { get; private set; }
    public int DecimalPlaces { get; private set; } = 2;
    public CurrencyStatus Status { get; private set; }
    public bool IsFunctionalCandidate { get; private set; }
    public string? CreatedBy { get; set; }
    public DateTime CreationDate { get; set; }

    public void SetProviders(IEnumerable<string> providers)
    {
        if (providers is null) throw new ArgumentNullException(nameof(providers));

        RateProviders = string.Join(",", providers
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim()));
    }

    public List<string> GetProviderList()
    {
        if (string.IsNullOrEmpty(RateProviders))
            return [];

        return RateProviders
            .Split(",", StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .ToList();
    }


    public static Currency Create(
        CurrencyCode code,
        string name,
        int decimalPlaces = 2,
        string? symbol = null,
        bool isFunctionalCandidate = true)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.NameRequired);
        if (decimalPlaces < 0 || decimalPlaces > 6)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.DecimalPlacesInvalid);

        return new Currency(
            code,
            name.Trim(),
            symbol?.Trim(),
            decimalPlaces,
            CurrencyStatus.Active,
            isFunctionalCandidate);
    }

    public void Update(string name, string? symbol, int decimalPlaces)
    {
        DisplayName = name.Trim();
        Symbol = symbol?.Trim();
        DecimalPlaces = decimalPlaces;
    }

    public void Deactivate()
    {
        if (Status == CurrencyStatus.Deprecated)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.DeprecatedCurrency);
        Status = CurrencyStatus.Inactive;
    }

    public void Activate()
    {
        Status = CurrencyStatus.Active;
    }
}
