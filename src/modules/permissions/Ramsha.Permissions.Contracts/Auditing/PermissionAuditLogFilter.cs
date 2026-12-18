namespace Ramsha.Permissions.Contracts;

public sealed class PermissionAuditLogFilter
{
    public string? ProviderName { get; set; }
    public Guid? TargetUserId { get; set; }
    public Guid? TargetRoleId { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public int Take { get; set; } = 50;
}
