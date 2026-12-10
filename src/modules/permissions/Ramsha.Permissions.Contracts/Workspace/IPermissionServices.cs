using System.Security.Claims;
using Ramsha;
namespace Ramsha.Permissions.Contracts;
public interface IEffectivePermissionsService
{
    Task<RamshaResult<EffectivePermissionsSnapshotDto>> GetForCurrentUserAsync(
        ClaimsPrincipal principal,
        EffectivePermissionsRequest? request,
        Guid? headerCompanyId,
        Guid? headerBranchId,
        CancellationToken cancellationToken = default);
}
public interface IPermissionTargetResolverService
{
    Task<RamshaResult<PermissionTargetOptionsDto>> GetOptionsAsync(
        string? search,
        CancellationToken cancellationToken = default);
    Task<RamshaResult<IReadOnlyList<PermissionTargetBranchOptionDto>>> GetBranchesAsync(
        Guid companyId,
        CancellationToken cancellationToken = default);
    Task<RamshaResult<ResolvedPermissionTargetDto>> ResolveAsync(
        ResolvePermissionTargetRequest request,
        CancellationToken cancellationToken = default);
}
public interface IPermissionAuditService
{
    Task RecordAsync(
        PermissionAuditEntry entry,
        CancellationToken cancellationToken = default);
    Task<RamshaResult<IReadOnlyList<PermissionAuditLogDto>>> GetListAsync(
        PermissionAuditLogFilter filter,
        CancellationToken cancellationToken = default);

}
public sealed record PermissionAuditEntry(
    string Operation,
    string? ProviderName,
    string? ProviderKey,
    Guid? TargetUserId,
    Guid? TargetRoleId,
    string? TargetRoleName,
    Guid? CompanyId,
    Guid? BranchId,
    object? Changes,
    bool Succeeded,
    string? ErrorCode = null,
    string? ErrorMessage = null);
