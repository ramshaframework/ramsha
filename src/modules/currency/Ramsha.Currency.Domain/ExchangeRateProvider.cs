using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public sealed class ExchangeRateProvider : AggregateRoot<Guid>, IEntityCreation
{
    private ExchangeRateProvider() { }

    private ExchangeRateProvider(Guid id, string code, string name,
    RateProviderMethod method,
        RateProviderKind kind, int fetchIntervalSeconds, bool isActive)
    {
        Id = id;
        Code = code;
        DisplayName = name;
        Method = method;
        Kind = kind;
        IsActive = isActive;
        FetchIntervalSeconds = fetchIntervalSeconds;
    }

    public string Code { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public RateProviderMethod Method { get; private set; }

    public RateProviderKind Kind { get; private set; }

    public int FetchIntervalSeconds { get; private set; }
    public bool IsActive { get; private set; }
    public string? CreatedBy { get; set; }
    public DateTime CreationDate { get; set; }


    public static ExchangeRateProvider Create(string code, string name,
    RateProviderMethod method,
        RateProviderKind kind, TimeSpan? fetchInterval = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.ProviderCodeRequired);

        var fetchIntervalSeconds = fetchInterval.HasValue
        ? (int)fetchInterval.Value.TotalSeconds
        : 0;

        if (method == RateProviderMethod.FetchInterval && fetchIntervalSeconds <= 0)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.FetchIntervalPositive);
        return new ExchangeRateProvider(
            Guid.NewGuid(),
            code,
            name.Trim(),
            method,
            kind,
            fetchIntervalSeconds,
            true);
    }

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}

// public sealed class ProviderCurrency : Entity
// {
//     public Guid ProviderId { get; private set; }
//     public string CurrencyCode { get; private set; } = null!;   // FK → Currencies.Id
//     public int Priority { get; private set; }                    // lower = preferred

//     public override object[] GetId()
//     {
//         return new object[] { ProviderId, CurrencyCode };
//     }
// }


public sealed class RateFetchLog : Entity<Guid>
{
    private RateFetchLog() { }
    private RateFetchLog(Guid id, string provider)
    {
        Id = id;
        Provider = provider;
    }

    public static RateFetchLog FromLogInfo(FetchLogInfo info)
    {
        return new RateFetchLog()
        {
            Id = info.Id,
            Provider = info.Provider,
            CompletedAt = info.CompletedAt,
            ErrorMessage = info.ErrorMessage,
            Outcome = info.Outcome,
            RatesInserted = info.RatesInserted,
            RatesSkipped = info.RatesSkipped,
            StartedAt = info.StartedAt
        };
    }

    public string Provider { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public FetchOutcome Outcome { get; private set; }
    public int RatesInserted { get; private set; }
    public int RatesSkipped { get; private set; }
    public string? ErrorMessage { get; private set; }

    public static RateFetchLog Start(string provider)
    {
        var log = new RateFetchLog(Guid.NewGuid(), provider)
        {
            Outcome = FetchOutcome.Pending,
            StartedAt = DateTime.UtcNow
        };
        return log;
    }

    private void EnsurePending()
    {
        if (Outcome != FetchOutcome.Pending)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.FetchLogCompleted, arguments: [Id, Outcome]);
    }


    public RateFetchLog Complete(int inserted, int skipped)
    {
        EnsurePending();

        RatesInserted = inserted;
        RatesSkipped = skipped;

        Outcome = inserted == 0
        ? FetchOutcome.NoChanges
        : skipped > 0
            ? FetchOutcome.Partial
            : FetchOutcome.Success;

        CompletedAt = DateTime.UtcNow;
        return this;
    }

    public RateFetchLog Cancel()
    {
        Outcome = FetchOutcome.Cancelled;
        return this;
    }

    public RateFetchLog Fail(string errorMessage)
    {
        EnsurePending();
        ErrorMessage = errorMessage;
        Outcome = FetchOutcome.Failed;
        CompletedAt = DateTime.UtcNow;
        return this;
    }


}
