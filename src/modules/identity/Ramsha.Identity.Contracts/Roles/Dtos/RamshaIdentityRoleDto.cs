namespace Ramsha.Identity.Contracts;

/// <summary>DTO representing an identity role.</summary>
public class RamshaIdentityRoleDto
{
    /// <summary>Gets or sets the role identifier as a string.</summary>
    public string Id { get; set; }

    /// <summary>Gets or sets the role name.</summary>
    public string Name { get; set; }

    /// <summary>Gets or sets whether the role is automatically assigned to new users.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Gets or sets whether the role is protected as a system role.</summary>
    public bool IsSystem { get; set; }
}
