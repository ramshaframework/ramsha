using Ramsha.Identity.Shared;
using Ramsha.Localization;

namespace Ramsha.Identity.Contracts;

/// <summary>Input DTO for creating a new identity role.</summary>
public class CreateRamshaIdentityRoleDto
{
    /// <summary>Gets or sets the role name.</summary>
    [LocalizedRequired<RamshaIdentityResource>, LocalizedStringLength<RamshaIdentityResource>(256)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets whether new users are assigned to this role by default.</summary>
    public bool IsDefault { get; set; }
}
