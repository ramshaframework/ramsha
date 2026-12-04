using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;


namespace Ramsha;

[method: JsonConstructor]
public record InternalError(
    string Code = INTERNAL_ERROR,
    string? Message = null,
    IEnumerable<NamedError>? Errors = null,
    RamshaErrorContext? Context = null
) : RamshaErrorResult(
    RamshaResultStatus.InternalError,
    Code,
    Message,
    Errors,
    Context
    )
{
    public InternalError(
        string Code = INTERNAL_ERROR,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    public static implicit operator Task<IRamshaResult>(InternalError error)
   => Task.FromResult<IRamshaResult>(error);
}