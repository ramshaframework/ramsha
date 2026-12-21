using System.Text.Json.Serialization;

namespace Ramsha;

/// <summary>
/// Base exception type for Ramsha framework errors with optional localization metadata.
/// </summary>
public class RamshaException : Exception
{
    private readonly string? _providedMessage;

    /// <summary>Initializes a new instance of <see cref="RamshaException"/>.</summary>
    public RamshaException() { }

    /// <summary>Initializes a new instance of <see cref="RamshaException"/> with a message.</summary>
    public RamshaException(string? message) : base(message)
    {
        _providedMessage = message;
    }

    /// <summary>Initializes a new instance of <see cref="RamshaException"/> with a message and inner exception.</summary>
    public RamshaException(string? message, Exception? inner) : base(message, inner)
    {
        _providedMessage = message;
    }

    /// <summary>Opt-in localization key. Existing exceptions without a code keep their handler behavior.</summary>
    public string? Code { get; init; }

    /// <summary>Gets or sets format arguments passed when localizing the error message.</summary>
    [JsonIgnore]
    public object?[]? LocalizationArguments { get; set; }

    /// <summary>Gets or sets an explicit localization resource key overriding <see cref="Code"/>.</summary>
    [JsonIgnore]
    public string? LocalizationKey { get; set; }

    /// <summary>Gets or sets an explicit localization resource type overriding the default error resource.</summary>
    [JsonIgnore]
    public Type? LocalizationResourceType { get; set; }

    /// <summary>Initializes a new instance of <see cref="RamshaException"/> with optional error code and localization arguments.</summary>
    public RamshaException(
        string? message = null,
        Exception? inner = null,
        string? code = null,
        params object?[] arguments) : this(message, inner)
    {
        Code = code ?? RamshaErrorsCodes.INTERNAL_ERROR;
        LocalizationArguments = arguments;
    }

    /// <summary>Creates a result without resolving culture/services or formatting arguments.</summary>
    public virtual RamshaErrorResult ToResult() => new(
        RamshaResultStatus.InternalError,
        Code ?? RamshaErrorsCodes.INTERNAL_ERROR,
        _providedMessage)
    {
        LocalizationArguments = LocalizationArguments,
        LocalizationKey = LocalizationKey,
        LocalizationResourceType = LocalizationResourceType
    };
}
