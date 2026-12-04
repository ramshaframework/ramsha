using static Ramsha.RamshaErrorsCodes;
using System.Text.Json.Serialization;


namespace Ramsha;

[method: JsonConstructor]
public record UnauthenticatedError(
    string Code = UNAUTHENTICATED,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.Unauthenticated,
    Code,
    Message,
    Errors,
    Context
)
{
    public UnauthenticatedError(
        string Code = UNAUTHENTICATED,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    public static implicit operator Task<IRamshaResult>(UnauthenticatedError error)
     => Task.FromResult<IRamshaResult>(error);
}
