using System.ComponentModel.DataAnnotations;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Updates only the named permissions; omitted assignments are unchanged.</summary>
public record UpdatePermissionsRequest(
    [Required] string ProviderName,
    [Required] string ProviderKey,
    [Required, MinLength(1), MaxLength(1000)] List<PermissionInput> Permissions);
