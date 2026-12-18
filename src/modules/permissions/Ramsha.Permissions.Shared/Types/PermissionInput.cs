using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Ramsha.Permissions.Shared;

/// <summary>A desired direct assignment or explicit branch override for one permission.</summary>
public record PermissionInput(
    [LocalizedRequired<RamshaPermissionsResource>] string Name,
    [property: JsonRequired] bool IsEnabled)
{
    /// <summary>Optional explicit branch state (RCB/UCB only). When present,
    /// IsEnabled must be true for Allow and false for Inherit/Deny.
    /// Legacy false still deletes the direct row; it never creates a denial.</summary>
    public PermissionOverrideState? OverrideState { get; init; }

    [JsonIgnore]
    public bool StoresDenial => OverrideState == PermissionOverrideState.Deny;
    [JsonIgnore]
    public bool RemovesDirectState => OverrideState == PermissionOverrideState.Inherit ||
        (OverrideState is null && !IsEnabled);
}
