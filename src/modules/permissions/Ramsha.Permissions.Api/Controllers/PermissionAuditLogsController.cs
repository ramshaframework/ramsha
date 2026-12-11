using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Api;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PermissionAuditLogsController(IPermissionAuditQueryService auditService) : RamshaApiController
{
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
