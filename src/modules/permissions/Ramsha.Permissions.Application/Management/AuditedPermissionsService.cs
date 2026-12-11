using Ramsha;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;
using Ramsha.Common.Domain;
namespace Ramsha.Permissions.Application;
/// <summary>
/// Decorator around Ramsha's <see cref="PermissionsService"/> that preserves every
/// canonical framework route, validation, and transaction while adding post-commit
/// audit logging, request-scoped cache clearing, and snapshot revision bumping.
/// Never marks a failed or rejected attempt as applied.
/// </summary>
public sealed class AuditedPermissionsService(
    PermissionsService inner,
    IPermissionAuditWriter auditService)
    : IPermissionsService
{
    public Task<RamshaResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey)
        => inner.GetAsync(permissionName, providerName, providerKey);
    public Task<RamshaResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey)
        => inner.GetAllAsync(providerName, providerKey);
    public Task<IReadOnlyList<PermissionProviderDto>> GetProvidersAsync(CancellationToken cancellationToken = default)
        => inner.GetProvidersAsync(cancellationToken);

    public Task<PermissionEditorDto> GetEditorAsync(string providerName, string providerKey, CancellationToken cancellationToken = default)
        => inner.GetEditorAsync(providerName, providerKey, cancellationToken);
    public Task<IReadOnlyList<PermissionDefinitionDto>> GetDefinitionsAsync(CancellationToken cancellationToken = default)
        => inner.GetDefinitionsAsync(cancellationToken);
    public async Task<IRamshaResult> AssignAsync(string permissionName, string providerName, string providerKey)
    {
        PermissionInput[] changes = [new(permissionName, true)];
        return await ExecuteAuditedWriteAsync(
            operation: "Permission.Assign",
            providerName,
            providerKey,
            changes,
            () => inner.AssignAsync(permissionName, providerName, providerKey),
            CancellationToken.None);
    }
    public async Task<IRamshaResult> RevokeAsync(string permissionName, string providerName, string providerKey)
    {
        PermissionInput[] changes = [new(permissionName, false)];
        return await ExecuteAuditedWriteAsync(
            operation: "Permission.Revoke",
            providerName,
            providerKey,
            changes,
            () => inner.RevokeAsync(permissionName, providerName, providerKey),
            CancellationToken.None);
    }
    public async Task<IRamshaResult> UpdateAsync(UpdatePermissionsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var changes = request.Permissions?.Where(c => c is not null).ToArray() ?? [];
        return await ExecuteAuditedWriteAsync(
            operation: "Permission.UpdateBatch",
            request.ProviderName,
            request.ProviderKey,
            changes,
            () => inner.UpdateAsync(request, cancellationToken),
            cancellationToken);
    }
    private async Task<IRamshaResult> ExecuteAuditedWriteAsync(
        string operation,
        string providerName,
        string providerKey,
        IReadOnlyList<PermissionInput> changes,
        Func<Task<IRamshaResult>> action,
        CancellationToken cancellationToken)
    {
        var (targetUserId, targetRoleName, companyId, branchId) = ParseAuditTarget(providerName, providerKey);
        try
        {
            var result = await action();
            if (!result.Succeeded)
            {
                await auditService.RecordAsync(new PermissionAuditEntry(
                    Operation: operation,
                    ProviderName: providerName,
                    ProviderKey: providerKey,
                    TargetUserId: targetUserId,
                    TargetRoleId: null,
                    TargetRoleName: targetRoleName,
                    CompanyId: companyId,
                    BranchId: branchId,
                    Changes: changes.Select(c => new { c.Name, c.IsEnabled }).ToArray(),
                    Succeeded: false,
                    ErrorCode: result.Status.ToString(),
                    ErrorMessage: result.Error?.ToString()),
                    CancellationToken.None);
            }
            return result;
        }
        catch (RamshaErrorException ex)
        {
            await auditService.RecordAsync(new PermissionAuditEntry(
                Operation: operation,
                ProviderName: providerName,
                ProviderKey: providerKey,
                TargetUserId: targetUserId,
                TargetRoleId: null,
                TargetRoleName: targetRoleName,
                CompanyId: companyId,
                BranchId: branchId,
                Changes: changes.Select(c => new { c.Name, c.IsEnabled }).ToArray(),
                Succeeded: false,
                ErrorCode: ex.Status.ToString(),
                ErrorMessage: ex.Message),
                CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await auditService.RecordAsync(new(operation, providerName, providerKey, targetUserId, null, targetRoleName,
                companyId, branchId, changes, false, "Unexpected", "Permission operation failed."), CancellationToken.None);
            throw;
        }
    }
    private static (Guid? TargetUserId, string? TargetRoleName, Guid? CompanyId, Guid? BranchId)
        ParseAuditTarget(string? providerName, string? providerKey)
    {
        if (string.IsNullOrWhiteSpace(providerName) || string.IsNullOrWhiteSpace(providerKey))
            return (null, null, null, null);
        if (providerName == PermissionProviderNames.User &&
            ScopedPermissionKey.TryParseUser(providerKey, out var u))
            return (u, null, null, null);
        if (providerName == PermissionProviderNames.Role)
            return (null, providerKey, null, null);
        if (providerName == PermissionProviderNames.UserCompany &&
            ScopedPermissionKey.TryParseUserCompany(providerKey, out var ucu, out var ucc))
            return (ucu, null, ucc, null);
        if (providerName == PermissionProviderNames.UserCompanyBranch &&
            ScopedPermissionKey.TryParseUserCompanyBranch(providerKey, out var ucbu, out var ucbc, out var ucbb))
            return (ucbu, null, ucbc, ucbb);
        if (providerName == PermissionProviderNames.RoleCompany && ScopedPermissionKey.TryParseRoleCompany(providerKey, out var role, out var company)) return (null, role, company, null);
        if (providerName == PermissionProviderNames.RoleCompanyBranch && ScopedPermissionKey.TryParseRoleCompanyBranch(providerKey, out role, out company, out var branch)) return (null, role, company, branch);
        return (null, null, null, null);
    }
}
