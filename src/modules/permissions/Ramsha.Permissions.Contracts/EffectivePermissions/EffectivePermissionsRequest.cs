namespace Ramsha.Permissions.Contracts;

/// <summary>Request payload specifying scope and optional permission filter for evaluating effective permissions.</summary>
public sealed class EffectivePermissionsRequest
{
    /// <summary>Gets or sets the optional target company identifier.</summary>
    public Guid? CompanyId { get; set; }

    /// <summary>Gets or sets the optional target branch identifier.</summary>
    public Guid? BranchId { get; set; }

    /// <summary>Gets or sets an optional subset of permission names to evaluate.</summary>
    public List<string>? Permissions { get; set; }
}
