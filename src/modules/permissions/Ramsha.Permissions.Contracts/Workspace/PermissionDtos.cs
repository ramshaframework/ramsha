using System.ComponentModel.DataAnnotations;
namespace Ramsha.Permissions.Contracts;
// ERP-specific contracts only. Ramsha's canonical management DTOs
// (PermissionProviderDto, PermissionEditorDto, PermissionEditorGroupDto,
// PermissionEditorItemDto, PermissionDefinitionDto, UpdatePermissionsRequest,
// PermissionInput, PermissionInfo) are consumed directly without duplication.
public sealed class EffectivePermissionsRequest
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public List<string>? Permissions { get; set; }
}
public sealed record EffectivePermissionsSnapshotDto(
    string UserId,
    Guid? CompanyId,
    Guid? BranchId,
    string ScopeMode,
    string Revision,
    DateTime GeneratedAtUtc,
    IReadOnlyList<string> EvaluatedPermissions,
    IReadOnlyList<string> GrantedPermissions,
    IReadOnlyList<string> EffectiveRoles,
    bool CanManagePermissions,
    IReadOnlyList<string> ManageableProviders,
    IReadOnlyList<string> DeclaredPermissions);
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
public sealed record ResolvedPermissionTargetDto(
    string ProviderName,
    string ProviderKey,
    string DisplayName,
    string? SecondaryLabel,
    Guid? UserId,
    Guid? RoleId,

    string? RoleName,
    bool? IsBaseRole,
    bool? IsTargetLockedOut,
    bool? HasTargetScopeMembership,
    Guid? CompanyId,
    string? CompanyCode,
    string? CompanyName,
    Guid? BranchId,
    string? BranchCode,
    string? BranchName,
    bool IsAllBranches,
    bool IsGlobalScope,
    bool IsSharedRole,
    bool CanRead,
    bool CanUpdate);
public sealed record PermissionTargetUserOptionDto(
    Guid Id,
    string UserName,
    string? Email,
    bool IsLockedOut);
public sealed record PermissionTargetRoleOptionDto(
    Guid Id,
    string Name,
    bool IsBase);
public sealed record PermissionTargetCompanyOptionDto(
    Guid Id,
    string Code,
    string DisplayName,
    bool CanManageAllBranches);
public sealed record PermissionTargetBranchOptionDto(
    Guid Id,
    Guid CompanyId,
    string Code,
    string DisplayName);
public sealed record PermissionTargetOptionsDto(
    IReadOnlyList<PermissionTargetUserOptionDto> Users,
    IReadOnlyList<PermissionTargetRoleOptionDto> Roles,
    IReadOnlyList<PermissionTargetCompanyOptionDto> Companies,
    IReadOnlyList<string> ManageableProviders,
    bool HasGlobalPermissionManagement);
public sealed class PermissionAuditLogFilter
{
    public string? ProviderName { get; set; }
    public Guid? TargetUserId { get; set; }
    public Guid? TargetRoleId { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public int Take { get; set; } = 50;
}
public sealed record PermissionAuditLogDto(
    Guid Id,
    DateTime TimestampUtc,
    Guid? ActorUserId,
    string? ActorUserName,
    string Operation,
    string? ProviderName,
    string? ProviderKey,
    Guid? TargetUserId,
    Guid? TargetRoleId,
    string? TargetRoleName,

    Guid? CompanyId,
    Guid? BranchId,
    string? ChangesJson,
    bool Succeeded,
    string? ErrorCode,
    string? ErrorMessage);
