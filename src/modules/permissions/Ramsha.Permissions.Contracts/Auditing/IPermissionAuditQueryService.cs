namespace Ramsha.Permissions.Contracts;

/// <summary>Authorized audit reads; scope filtering precedes paging.</summary>
public interface IPermissionAuditQueryService
{
    Task<RamshaResult<IReadOnlyList<PermissionAuditLogDto>>> GetListAsync(PermissionAuditLogFilter filter, CancellationToken cancellationToken = default);
}
