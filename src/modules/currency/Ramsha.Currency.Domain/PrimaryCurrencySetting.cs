using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public sealed class BaseCurrencySetting : AggregateRoot<Guid>, IEntityCreation
{
    private BaseCurrencySetting() { }

    private BaseCurrencySetting(
        Guid id,
        Guid? ownerId,
        CurrencyCode code,
        DateTime effectiveFromUtc,
        string? notes)
    {
        Id = id;
        OwnerId = ownerId;
        Code = code;
        EffectiveFromUtc = effectiveFromUtc;
        Notes = notes;
    }

    public Guid? OwnerId { get; private set; }
    public CurrencyCode Code { get; private set; }
    public DateTime EffectiveFromUtc { get; private set; }
    public DateTime? EffectiveToUtc { get; private set; }
    public string? Notes { get; private set; }
    public bool IsCurrent => EffectiveToUtc is null;

    public string? CreatedBy { get; set; }
    public DateTime CreationDate { get; set; }

    public static BaseCurrencySetting Create(
        Guid? ownerId,
        CurrencyCode code,
        string? notes = null)
    {
        return new BaseCurrencySetting(
            Guid.NewGuid(),
            ownerId,
            code,
            DateTime.UtcNow,
            notes?.Trim())
        {
        };
    }

    public void Terminate(DateTime atUtc, string? notes = null)
    {
        if (!IsCurrent)
            throw new RamshaErrorException(RamshaResultStatus.Invalid, code: CurrencyErrorCodes.BaseAlreadyTerminated);
        EffectiveToUtc = atUtc;
        if (!string.IsNullOrWhiteSpace(notes))
            Notes = string.IsNullOrWhiteSpace(Notes) ? notes : $"{Notes}\n{notes}";
    }
}
