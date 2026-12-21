using System.Text.Json.Serialization;

namespace Ramsha;

/// <summary>
/// Base contract for all Ramsha operation outcomes.
/// </summary>
[IRamshaResultJsonConverter]
public interface IRamshaResult
{
    /// <summary>Gets the standardized outcome status code.</summary>
    public RamshaResultStatus Status { get; }

    /// <summary>Gets the structured error payload when <see cref="Succeeded"/> is <see langword="false"/>.</summary>
    [JsonIgnore]
    RamshaErrorResult? Error { get; }

    /// <summary>Gets a value indicating whether the operation succeeded.</summary>
    bool Succeeded { get; }
}
