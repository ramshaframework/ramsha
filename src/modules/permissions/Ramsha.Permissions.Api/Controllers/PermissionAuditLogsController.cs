using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Permissions.Api;

[Authorize]
[Route("/api/permissions/audit-logs")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PermissionAuditLogsController(IServiceProvider services) : RamshaApiController
{
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PermissionAuditLogDto>>> GetAuditLogs(
        [FromQuery] PermissionAuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        // Keep API/Contracts-only hosts independent of the optional query implementation.
        if (services.GetService<IOptions<PermissionManagementOptions>>()?.Value.Enabled != true)
            throw new RamshaErrorException(RamshaResultStatus.NotFound);
        var auditService = services.GetRequiredService<IPermissionAuditQueryService>();
        return RamshaResult(await auditService.GetListAsync(filter, cancellationToken));
    }
}
