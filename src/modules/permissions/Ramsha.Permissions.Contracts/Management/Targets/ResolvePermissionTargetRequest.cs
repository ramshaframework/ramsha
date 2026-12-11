using Ramsha.Permissions.Shared;
using Ramsha.Localization;
using System.ComponentModel.DataAnnotations;

namespace Ramsha.Permissions.Contracts;

public sealed class ResolvePermissionTargetRequest
{
    [LocalizedRequired<RamshaPermissionsResource>]
    public string ProviderName { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public Guid? RoleId { get; set; }
    public string? RoleName { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
}
