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
    /// <summary>Gets optional composite-format arguments used during localization.</summary>
    [JsonIgnore]
    public object?[]? LocalizationArguments { get; init; }

    /// <summary>Gets an optional explicit localization key overriding <see cref="Code"/>.</summary>
    [JsonIgnore]
    public string? LocalizationKey { get; init; }

    /// <summary>Gets an optional resource type overriding the default error resource.</summary>
    [JsonIgnore]
    public Type? LocalizationResourceType { get; init; }

    /// <summary>Initializes a <see cref="NamedError"/> carrying localization format arguments.</summary>
    public NamedError(string Key, string? Message = null, string? Code = null, params object?[] arguments)
        : this(Key, Message, Code)
    {
        LocalizationArguments = arguments;
    }
}

/// <summary>
/// Provides detailed information about a key-specific error.
/// </summary>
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
    /// <summary>Fatal or blocking error.</summary>
    Error,

    /// <summary>Non-blocking warning.</summary>
    Warning,

    /// <summary>Informational diagnostic message.</summary>
    Information,
}
