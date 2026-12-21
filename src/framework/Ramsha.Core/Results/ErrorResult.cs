using System.Text;
using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;

/// <summary>
/// Non-generic error outcome carrying status, code, optional message, field errors, and diagnostics.
/// </summary>
[method: JsonConstructor]
public record RamshaErrorResult(
    RamshaResultStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string Code = ERROR,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Message = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IEnumerable<NamedError>? Errors = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    RamshaErrorContext? Context = null
) : RamshaResult(Status), IRamshaErrorResult
{
    /// <summary>Arguments formatted in the response culture when Message is blank.</summary>
    [JsonIgnore]
    public object?[]? LocalizationArguments { get; init; }

    /// <summary>Optional explicit localization key overriding <see cref="Code"/>.</summary>
    [JsonIgnore]
    public string? LocalizationKey { get; init; }

    /// <summary>Optional resource type overriding the default error resource.</summary>
    [JsonIgnore]
    public Type? LocalizationResourceType { get; init; }

    /// <summary>Initializes a <see cref="RamshaErrorResult"/> carrying localization format arguments.</summary>
    public RamshaErrorResult(
        RamshaResultStatus Status,
        string Code = ERROR,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Status, Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    /// <summary>Implicitly wraps this error in a completed <see cref="Task{IRamshaResult}"/>.</summary>
    public static implicit operator Task<IRamshaResult>(RamshaErrorResult error)
        => Task.FromResult<IRamshaResult>(error);

    /// <inheritdoc />
    [JsonIgnore]
    public override RamshaErrorResult? Error => this;

    /// <inheritdoc />
    public override bool Succeeded => false;

    /// <inheritdoc />
    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(", Code = ").Append(Code).Append(", Message = ").Append(Message);
        return true;
    }
}

/// <summary>
/// Typed error outcome convertible from <see cref="RamshaResult{T}"/>.
/// </summary>
[method: JsonConstructor]
public record RamshaErrorResult<T>(
    RamshaResultStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string Code = ERROR,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Message = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IEnumerable<NamedError>? Errors = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    RamshaErrorContext? Context = null
) : RamshaResult<T>(Status), IRamshaErrorResult
{
    /// <summary>Arguments formatted in the response culture when Message is blank.</summary>
    [JsonIgnore]
    public object?[]? LocalizationArguments { get; init; }

    /// <summary>Optional explicit localization key overriding <see cref="Code"/>.</summary>
    [JsonIgnore]
    public string? LocalizationKey { get; init; }

    /// <summary>Optional resource type overriding the default error resource.</summary>
    [JsonIgnore]
    public Type? LocalizationResourceType { get; init; }

    /// <summary>Initializes a <see cref="RamshaErrorResult{T}"/> carrying localization format arguments.</summary>
    public RamshaErrorResult(
        RamshaResultStatus Status,
        string Code = ERROR,
        string? Message = null,
        IEnumerable<NamedError>? Errors = null,
        RamshaErrorContext? Context = null,
        params object?[] arguments)
        : this(Status, Code, Message, Errors, Context)
    {
        LocalizationArguments = arguments;
    }

    /// <inheritdoc />
    [JsonIgnore]
    public override RamshaErrorResult? Error => new(Status, Code, Message, Errors, Context)
    {
        LocalizationArguments = LocalizationArguments,
        LocalizationKey = LocalizationKey,
        LocalizationResourceType = LocalizationResourceType
    };

    /// <inheritdoc />
    public override bool Succeeded => false;

    /// <inheritdoc />
    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(", Code = ").Append(Code).Append(", Message = ").Append(Message);
        return true;
    }
}
