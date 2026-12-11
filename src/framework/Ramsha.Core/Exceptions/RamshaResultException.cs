namespace Ramsha;

[Serializable]
public class RamshaErrorException : RamshaException
{
    public RamshaErrorException(
        RamshaResultStatus status,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        RamshaErrorContext? context = null,
        Exception? innerException = null
    )
        : base(message, innerException)
    {

        _providedMessage = message;
        Status = status;
        Errors = errors;
        Context = context;
    }

    public RamshaErrorException(
        RamshaResultStatus status,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        RamshaErrorContext? context = null,
        Exception? innerException = null,
        string? code = null,
        params object?[] arguments)
        : this(status, message, errors, context, innerException)
    {
        Code = code;
        LocalizationArguments = arguments;
    }

    private readonly string? _providedMessage;

    public IEnumerable<NamedError>? Errors { get; }
    public RamshaErrorContext? Context { get; }
    public RamshaResultStatus Status { get; }

    public RamshaErrorException WithData(string name, object value)
    {
        Data[name] = value;
        return this;
    }
    public override RamshaErrorResult ToResult() =>
        new(
            Status: Status,
            Message: _providedMessage,
            Code: Code ?? Status.ToString(),
            Errors: Errors,
            Context: Context is null
                ? new(
                    ExceptionMeta: new(this)
                    {
                        InnerExceptions = InnerException is null
                            ? null
                            : [new(InnerException)],
                    }
                )
                : Context with
                {
                    ExceptionMeta = new(this)
                    {
                        InnerExceptions = InnerException is null
                            ? Context.ExceptionMeta is null
                                ? null
                                : [Context.ExceptionMeta.Value]
                            : Context.ExceptionMeta is null
                                ? ErrorExceptionMeta.BuildInternalErrors(this)
                                :
                                [
                                    .. ErrorExceptionMeta.BuildInternalErrors(this),
                                    Context.ExceptionMeta.Value,
                                ],
                    },
                }
        ) { LocalizationArguments = MessageLocalizationArguments ?? LocalizationArguments, LocalizationKey = LocalizationKey, LocalizationResourceType = LocalizationResourceType };
}
