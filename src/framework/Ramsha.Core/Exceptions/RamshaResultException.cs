namespace Ramsha;

/// <summary>
/// Exception carrying a structured <see cref="RamshaResultStatus"/>, optional named errors, and diagnostic context.
/// </summary>
[Serializable]
public class RamshaErrorException : RamshaException
{
    private readonly string? _providedMessage;

    /// <summary>Initializes a new instance of <see cref="RamshaErrorException"/>.</summary>
    public RamshaErrorException(
        RamshaResultStatus status,
        string? message = null,
        IEnumerable<NamedError>? errors = null,
        RamshaErrorContext? context = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        _providedMessage = message;
        Status = status;
        Errors = errors;
        Context = context;
    }

    /// <summary>Initializes a new instance of <see cref="RamshaErrorException"/> with localization code and arguments.</summary>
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

    /// <summary>Gets optional named validation or field errors.</summary>
    public IEnumerable<NamedError>? Errors { get; }

    /// <summary>Gets optional structured error diagnostic context.</summary>
    public RamshaErrorContext? Context { get; }

    /// <summary>Gets the standardized result status code.</summary>
    public RamshaResultStatus Status { get; }

    /// <summary>Attaches a key-value pair to <see cref="Exception.Data"/> and returns this instance.</summary>
    public RamshaErrorException WithData(string name, object value)
    {
        Data[name] = value;
        return this;
    }

    /// <inheritdoc />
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
                    })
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
                })
        {
            LocalizationArguments = LocalizationArguments,
            LocalizationKey = LocalizationKey,
            LocalizationResourceType = LocalizationResourceType
        };
}
