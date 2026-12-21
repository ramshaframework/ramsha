using System.Text;
using System.Text.Json.Serialization;

namespace Ramsha;

/// <summary>
/// Base record implementation of <see cref="IRamshaResult"/>.
/// </summary>
public record RamshaResult(RamshaResultStatus Status) : IRamshaResult
{
    /// <inheritdoc />
    [JsonIgnore]
    public virtual RamshaErrorResult? Error => null;

    /// <inheritdoc />
    public virtual bool Succeeded => (int)Status is >= 200 and < 400 or >= 2000;

    // Error is a navigation/convenience property, not part of the payload.
    // The synthesized record printer would otherwise follow Error => this.
    /// <inheritdoc />
    protected virtual bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Status = ").Append(Status).Append(", Succeeded = ").Append(Succeeded);
        return true;
    }
}

/// <summary>
/// Base typed result supporting implicit conversions from payload values and <see cref="RamshaErrorResult"/>.
/// </summary>
public record RamshaResult<T>(RamshaResultStatus Status) : RamshaResult(Status)
{
    /// <summary>Gets the typed payload value when successful, or default otherwise.</summary>
    public virtual T? Value => default;

    /// <summary>Implicitly wraps <paramref name="value"/> in a <see cref="SuccessResult{TValue}"/>.</summary>
    public static implicit operator RamshaResult<T>(T value)
        => new SuccessResult<T>(value);

    /// <summary>Implicitly converts an error result into a failed <see cref="RamshaResult{T}"/>.</summary>
    public static implicit operator RamshaResult<T>(RamshaErrorResult? error)
        => error is not null
            ? new RamshaErrorResult<T>(error.Status, error.Code, error.Message, error.Errors, error.Context)
            {
                LocalizationArguments = error.LocalizationArguments,
                LocalizationKey = error.LocalizationKey,
                LocalizationResourceType = error.LocalizationResourceType
            }
            : new RamshaErrorResult<T>(RamshaResultStatus.Unknown);
}
