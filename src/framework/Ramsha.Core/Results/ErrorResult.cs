

using System.Text;
using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;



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
    [JsonIgnore]
    public string? LocalizationKey { get; init; }
    [JsonIgnore]
    public Type? LocalizationResourceType { get; init; }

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

    public static implicit operator Task<IRamshaResult>(RamshaErrorResult error)
    => Task.FromResult<IRamshaResult>(error);
    [JsonIgnore]
    public override RamshaErrorResult? Error => this;
    public override bool Succeeded => false;

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(", Code = ").Append(Code).Append(", Message = ").Append(Message);
        return true;
    }

}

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
    [JsonIgnore]
    public string? LocalizationKey { get; init; }
    [JsonIgnore]
    public Type? LocalizationResourceType { get; init; }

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

    [JsonIgnore]
    public override RamshaErrorResult? Error => new(Status, Code, Message, Errors, Context) { LocalizationArguments = LocalizationArguments, LocalizationKey = LocalizationKey, LocalizationResourceType = LocalizationResourceType };
    public override bool Succeeded => false;

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(", Code = ").Append(Code).Append(", Message = ").Append(Message);
        return true;
    }

}



