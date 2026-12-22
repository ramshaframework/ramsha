namespace Ramsha.Permissions.Contracts;

/// <summary>Filter criteria for querying permission audit logs.</summary>
public sealed class PermissionAuditLogFilter
{
    /// <summary>Gets or sets the optional permission provider code filter.</summary>
    public string? ProviderName { get; set; }

    /// <summary>Gets or sets the optional target user identifier filter.</summary>
    public Guid? TargetUserId { get; set; }

    /// <summary>Gets or sets the optional target role identifier filter.</summary>
    public Guid? TargetRoleId { get; set; }

    /// <summary>Gets or sets the optional company identifier filter.</summary>
    public Guid? CompanyId { get; set; }

    /// <summary>Gets or sets the optional branch identifier filter.</summary>
    public Guid? BranchId { get; set; }

    /// <summary>Gets or sets the maximum number of audit entries to return (default 50, clamped server-side).</summary>
    public int Take { get; set; } = 50;
}
