using System.Text.Json.Serialization;

namespace Ramsha;

public class RamshaException : Exception
{
    private readonly string? _providedMessage;

    public RamshaException() { }

    public RamshaException(string? message) : base(message)
    {
        _providedMessage = message;
    }

    public RamshaException(string? message, Exception? inner) : base(message, inner)
    {
        _providedMessage = message;
    }

    /// <summary>Opt-in localization key. Existing exceptions without a code keep their handler behavior.</summary>
    public string? Code { get; init; }

    [JsonIgnore]
    public object?[]? LocalizationArguments { get; init; }
    [JsonIgnore]
    public object?[]? MessageLocalizationArguments { get; set; }
    [JsonIgnore]
    public string? LocalizationKey { get; set; }
    [JsonIgnore]
    public Type? LocalizationResourceType { get; set; }

    public RamshaException(string? message = null, Exception? inner = null,
        string? code = null, params object?[] arguments) : this(message, inner)
    {
        Code = code ?? RamshaErrorsCodes.INTERNAL_ERROR;
        LocalizationArguments = arguments;
    }

    /// <summary>Creates a result without resolving culture/services or formatting arguments.</summary>
    public virtual RamshaErrorResult ToResult() => new(
        RamshaResultStatus.InternalError, Code ?? RamshaErrorsCodes.INTERNAL_ERROR, _providedMessage)
        { LocalizationArguments = MessageLocalizationArguments ?? LocalizationArguments, LocalizationKey = LocalizationKey, LocalizationResourceType = LocalizationResourceType };
}
