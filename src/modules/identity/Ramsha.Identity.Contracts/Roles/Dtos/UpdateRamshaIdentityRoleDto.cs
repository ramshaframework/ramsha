using Ramsha.Identity.Shared;
using Ramsha.Localization;

namespace Ramsha.Identity.Contracts;

/// <summary>Input DTO for updating an identity role.</summary>
public class UpdateRamshaIdentityRoleDto
{
    /// <summary>Gets or sets the updated role name.</summary>
    [LocalizedRequired<RamshaIdentityResource>, LocalizedStringLength<RamshaIdentityResource>(256)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets an optional update to the default-role flag.</summary>
    public bool? IsDefault { get; set; }
}
