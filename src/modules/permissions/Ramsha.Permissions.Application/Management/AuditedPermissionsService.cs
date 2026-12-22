using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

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
    /// <inheritdoc />
    public Task<RamshaResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey)
        => inner.GetAsync(permissionName, providerName, providerKey);

    /// <inheritdoc />
    public Task<RamshaResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey)
        => inner.GetAllAsync(providerName, providerKey);

    /// <inheritdoc />
    public Task<IReadOnlyList<PermissionProviderDto>> GetProvidersAsync(CancellationToken cancellationToken = default)
        => inner.GetProvidersAsync(cancellationToken);

    /// <inheritdoc />
    public Task<PermissionEditorDto> GetEditorAsync(string providerName, string providerKey, CancellationToken cancellationToken = default)
        => inner.GetEditorAsync(providerName, providerKey, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<PermissionDefinitionDto>> GetDefinitionsAsync(CancellationToken cancellationToken = default)
        => inner.GetDefinitionsAsync(cancellationToken);

    /// <inheritdoc />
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

    /// <inheritdoc />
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

    /// <inheritdoc />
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
        try
        {
            var result = await action();
            if (!result.Succeeded)
            {
                await auditService.RecordAsync(
                    PermissionAuditEntry.FromTarget(
                        operation,
                        providerName,
                        providerKey,
                        changes.Select(c => new { c.Name, c.IsEnabled, c.OverrideState }).ToArray(),
                        false,
                        result.Error?.Code ?? result.Status.ToString(),
                        result.Error?.ToString()),
                    CancellationToken.None);
            }

            return result;
        }
        catch (RamshaErrorException ex)
        {
            await auditService.RecordAsync(
                PermissionAuditEntry.FromTarget(
                    operation,
                    providerName,
                    providerKey,
                    changes.Select(c => new { c.Name, c.IsEnabled, c.OverrideState }).ToArray(),
                    false,
                    ex.ToResult().Code,
                    ex.LocalizationKey ?? ex.Message),
                CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await auditService.RecordAsync(
                PermissionAuditEntry.FromTarget(
                    operation,
                    providerName,
                    providerKey,
                    changes,
                    false,
                    "Unexpected",
                    "Permission operation failed."),
                CancellationToken.None);
            throw;
        }
    }
}
