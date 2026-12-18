using System.Text;
using System.Text.Json.Serialization;

namespace Ramsha;

public record RamshaResult(RamshaResultStatus Status)
: IRamshaResult
{
    [JsonIgnore]
    public virtual RamshaErrorResult? Error
    => null;

    public virtual bool Succeeded
     => (int)Status is >= 200 and < 400 or >= 2000;

    // Error is a navigation/convenience property, not part of the payload.
    // The synthesized record printer would otherwise follow Error => this.
    protected virtual bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Status = ").Append(Status).Append(", Succeeded = ").Append(Succeeded);
        return true;
    }
}

public record RamshaResult<T>(RamshaResultStatus Status) : RamshaResult(Status)
{
    public virtual T? Value => default;

    public static implicit operator RamshaResult<T>(T value)
    => new SuccessResult<T>(value);

    public static implicit operator RamshaResult<T>(RamshaErrorResult? error)
    =>
     error is not null ? new RamshaErrorResult<T>(error.Status, error.Code, error.Message, error.Errors, error.Context) { LocalizationArguments = error.LocalizationArguments, LocalizationKey = error.LocalizationKey, LocalizationResourceType = error.LocalizationResourceType }
    : new RamshaErrorResult<T>(RamshaResultStatus.Unknown);


}




