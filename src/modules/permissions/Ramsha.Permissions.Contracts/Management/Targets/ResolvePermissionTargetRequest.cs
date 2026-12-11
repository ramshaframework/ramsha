using System.ComponentModel.DataAnnotations;

namespace Ramsha.Permissions.Contracts;

public sealed class ResolvePermissionTargetRequest
{
    [Required]
    public string ProviderName { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public Guid? RoleId { get; set; }
    public string? RoleName { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
}
