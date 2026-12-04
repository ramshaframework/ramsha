

using System.Text;
using System.Text.Json.Serialization;
using static Ramsha.RamshaErrorsCodes;

namespace Ramsha;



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
    [JsonIgnore]
    public override RamshaErrorResult? Error => new(Status, Code, Message, Errors, Context);
    public override bool Succeeded => false;

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(", Code = ").Append(Code).Append(", Message = ").Append(Message);
        return true;
    }

}



