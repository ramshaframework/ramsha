using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;


namespace Ramsha;

[method: JsonConstructor]
public record InvalidError(
    string Code = INVALID,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.Invalid,
    Code,
    Message,
    Errors,
    Context
    )
{
    public InvalidError(
        string Code = INVALID,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    public static implicit operator Task<IRamshaResult>(InvalidError error)
   => Task.FromResult<IRamshaResult>(error);
}
