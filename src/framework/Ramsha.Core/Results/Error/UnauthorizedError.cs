using static Ramsha.RamshaErrorsCodes;
using System.Text.Json.Serialization;


namespace Ramsha;

[method: JsonConstructor]
public record ForbiddenError(
    string Code = FORBIDDEN,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.Forbidden,
    Code,
    Message,
    Errors,
    Context
)
{
    public ForbiddenError(
        string Code = FORBIDDEN,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    public static implicit operator Task<IRamshaResult>(ForbiddenError error)
     => Task.FromResult<IRamshaResult>(error);
}
