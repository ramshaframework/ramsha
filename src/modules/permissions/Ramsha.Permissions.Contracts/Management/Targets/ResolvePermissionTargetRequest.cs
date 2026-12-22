using Ramsha.Localization;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Contracts;

/// <summary>Request payload identifying a permission target whose canonical key should be resolved.</summary>
public sealed class ResolvePermissionTargetRequest
{
    /// <summary>Gets or sets the target permission provider code.</summary>
    [LocalizedRequired<RamshaPermissionsResource>]
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional user identifier.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Gets or sets the optional role identifier (preferred over <see cref="RoleName"/>).</summary>
    public Guid? RoleId { get; set; }

    /// <summary>Gets or sets the optional exact role name.</summary>
    public string? RoleName { get; set; }

    /// <summary>Gets or sets the optional company identifier.</summary>
    public Guid? CompanyId { get; set; }

    /// <summary>Gets or sets the optional branch identifier.</summary>
    public Guid? BranchId { get; set; }
}
