using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Ramsha.Permissions.Shared;

/// <summary>A desired direct assignment for one permission.</summary>
public record PermissionInput(
    [LocalizedRequired<RamshaPermissionsResource>] string Name,
    [property: JsonRequired] bool IsEnabled);
