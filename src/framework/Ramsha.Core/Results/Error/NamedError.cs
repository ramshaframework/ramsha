
using System.Text.Json.Serialization;

namespace Ramsha;

/// <summary>
/// Represents an error associated with a specific name or key (e.g., a property or field).
/// </summary>
/// <param name="Key">The key or field name that the error relates to.</param>
/// <param name="Message">Explicit message; blank messages are localized using Code.</param>
/// <param name="Code">Localization key and machine-readable code.</param>
[method: JsonConstructor]
public record NamedError(
    string Key,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Message = null,
    string? Code = null
)
{
    [JsonIgnore]
    public object?[]? LocalizationArguments { get; init; }
    [JsonIgnore]
    public string? LocalizationKey { get; init; }
    [JsonIgnore]
    public Type? LocalizationResourceType { get; init; }

    public NamedError(string Key, string? Message = null, string? Code = null, params object?[] arguments)
        : this(Key, Message, Code)
    {
        LocalizationArguments = arguments;
    }
}

/// <summary>
/// Provides detailed information about a key-specific error.
/// </summary>
/// <param name="Message">A human-readable error message for the key error.</param>
/// <param name="Code">A machine-readable error code for the key error.</param>
/// <param name="Severity">Severity of the error detail.</param>
/// <param name="Meta">Optional extensibility payload.</param>
public record NamedErrorDetails(

    ErrorSeverity Severity = ErrorSeverity.Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Meta = null
);

/// <summary>
/// Severity classification for error details.
/// </summary>
public enum ErrorSeverity
{
    Error,
    Warning,
    Information,
}
