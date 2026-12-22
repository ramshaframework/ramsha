namespace Ramsha.Permissions.Contracts;

/// <summary>Authorized audit reads; scope filtering precedes paging.</summary>
public interface IPermissionAuditQueryService
{
    /// <summary>Returns permission audit log entries matching <paramref name="filter"/> within the caller's authorized scope.</summary>
    Task<RamshaResult<IReadOnlyList<PermissionAuditLogDto>>> GetListAsync(
        PermissionAuditLogFilter filter,
        CancellationToken cancellationToken = default);
}
