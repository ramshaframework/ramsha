using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Updates only the named permissions; omitted assignments are unchanged.</summary>
public record UpdatePermissionsRequest(
    [LocalizedRequired<RamshaPermissionsResource>] string ProviderName,
    [LocalizedRequired<RamshaPermissionsResource>] string ProviderKey,
    [LocalizedRequired<RamshaPermissionsResource>, LocalizedMinLength<RamshaPermissionsResource>(1), LocalizedMaxLength<RamshaPermissionsResource>(1000)] List<PermissionInput> Permissions);
