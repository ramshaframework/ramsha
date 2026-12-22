using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Api;

/// <summary>
/// Exposes read-only endpoints for querying permission audit log entries within authorized scopes.
/// </summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PermissionAuditLogsController(IPermissionAuditQueryService auditService) : RamshaApiController
{
    /// <summary>
    /// Returns recent permission audit log entries matching <paramref name="filter"/> and the caller's authorized scope.
    /// </summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PermissionAuditLogDto>>> GetAuditLogs(
        [FromQuery] PermissionAuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return RamshaResult(await auditService.GetListAsync(filter, cancellationToken));
    }
}
