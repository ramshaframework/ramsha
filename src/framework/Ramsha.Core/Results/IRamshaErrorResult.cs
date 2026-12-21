using System.Text.Json.Serialization;

namespace Ramsha;

/// <summary>
/// Contract for failed operation results carrying a machine-readable code, message, and optional field errors.
/// </summary>
public interface IRamshaErrorResult : IRamshaResult
{
    /// <summary>Server-side composite-format arguments; never part of the JSON contract.</summary>
    [JsonIgnore]
    object?[]? LocalizationArguments => null;

    /// <summary>Optional explicit localization key overriding <see cref="Code"/>.</summary>
    [JsonIgnore]
    string? LocalizationKey => null;

    /// <summary>Optional resource type overriding the default error resource.</summary>
    [JsonIgnore]
    Type? LocalizationResourceType => null;

    /// <summary>Machine-readable error code.</summary>
    string Code { get; }

    /// <summary>Human-readable error message.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Message { get; }

    /// <summary>Collection of errors associated with specific keys or fields.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IEnumerable<NamedError>? Errors { get; }

    /// <summary>Additional context data for diagnostics and tracing.</summary>
    [JsonIgnore]
    RamshaErrorContext? Context { get; }
}
