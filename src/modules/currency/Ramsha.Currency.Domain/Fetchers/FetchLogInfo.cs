using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class FetchLogInfo
{

    private FetchLogInfo()
    {

    }
    private FetchLogInfo(Guid id, string provider)
    {
        Id = id;
        Provider = provider;
    }

    public static FetchLogInfo Start(string provider)
    {
        return new FetchLogInfo(Guid.NewGuid(), provider)
        {
            Outcome = FetchOutcome.Pending,
            StartedAt = DateTime.UtcNow
        };
    }

    public Guid Id { get; private set; }
    public string Provider { get; private set; }
    public FetchOutcome Outcome { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public int RatesInserted { get; private set; }
    public int RatesSkipped { get; private set; }
    public string? ErrorMessage { get; private set; }


    private void EnsurePending()
    {
        if (Outcome != FetchOutcome.Pending)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.FetchLogCompleted, arguments: [Id, Outcome]);
    }


    public FetchLogInfo Complete(int inserted, int skipped)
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

    public FetchLogInfo Cancel()
    {
        Outcome = FetchOutcome.Cancelled;
        return this;
    }

    public FetchLogInfo Fail(string errorMessage)
    {
        EnsurePending();
        ErrorMessage = errorMessage;
        Outcome = FetchOutcome.Failed;
        CompletedAt = DateTime.UtcNow;
        return this;
    }

}
