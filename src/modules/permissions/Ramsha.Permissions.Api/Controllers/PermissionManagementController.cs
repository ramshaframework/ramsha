using Ramsha.AspNetCore;
using Ramsha.Permissions.Shared;
using Ramsha.Permissions.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
namespace Ramsha.Permissions.Api;
/// <summary>
/// Optional permission workspace endpoints extending Ramsha's canonical
/// <c>/api/permissions/*</c> endpoints without replacing or duplicating them.
/// Deliberately omits <c>[OrganizationContext]</c> so the admin editor's target
/// scope stays decoupled from the actor's active session headers. Scoped role
/// assignment management is owned by Organization.

/// </summary>
[Authorize]
[Route("/api/permissions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PermissionManagementController(IServiceProvider services) : RamshaApiController
{
    private T Required<T>() where T : notnull
    {
        if (services.GetService<IOptions<PermissionManagementOptions>>()?.Value.Enabled != true)
            throw new RamshaErrorException(RamshaResultStatus.NotFound);
        return services.GetRequiredService<T>();
    }
    private IEffectivePermissionsService effectivePermissionsService => Required<IEffectivePermissionsService>();
    private IPermissionTargetResolverService targetResolverService => Required<IPermissionTargetResolverService>();
    private IPermissionAuditQueryService auditService => Required<IPermissionAuditQueryService>();
    private const string CompanyHeader = "X-Company-Id";
    private const string BranchHeader = "X-Branch-Id";
    /// <summary>
    /// Returns the authenticated caller's own effective permissions snapshot for the
    /// requested (or header-indicated) company/branch scope in a single call.
    /// Does NOT require permission-management privileges.
    /// </summary>
    [HttpPost("effective")]
    public async Task<ActionResult<EffectivePermissionsSnapshotDto>> GetEffectivePost(
        [FromBody] EffectivePermissionsRequest? request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        var (headerCompanyId, headerBranchId, invalidHeader) = ReadScopeHeaders();
        if (invalidHeader)
            return BadRequest(new { error = RamshaResults.Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidOrganizationScopeHeader).LocalizeForResponse(HttpContext).Message });
        var result = await effectivePermissionsService.GetForCurrentUserAsync(
            NormalizeScope(request, headerCompanyId, headerBranchId),
            cancellationToken);
        return RamshaResult(result);
    }
    [HttpGet("effective")]
    public async Task<ActionResult<EffectivePermissionsSnapshotDto>> GetEffectiveGet(
        [FromQuery] Guid? companyId,
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        var (headerCompanyId, headerBranchId, invalidHeader) = ReadScopeHeaders();
        if (invalidHeader)
            return BadRequest(new { error = RamshaResults.Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidOrganizationScopeHeader).LocalizeForResponse(HttpContext).Message });
        var request = companyId.HasValue || branchId.HasValue
            ? new EffectivePermissionsRequest { CompanyId = companyId, BranchId = branchId }
            : null;
        var result = await effectivePermissionsService.GetForCurrentUserAsync(
            NormalizeScope(request, headerCompanyId, headerBranchId),
            cancellationToken);
        return RamshaResult(result);
    }
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet("targets/options")]
    public async Task<ActionResult<PermissionTargetOptionsDto>> GetTargetOptions(
        [FromQuery] string? search,
        CancellationToken cancellationToken)

    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return RamshaResult(await targetResolverService.GetOptionsAsync(search, cancellationToken));
    }
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet("targets/companies/{companyId:guid}/branches")]
    public async Task<ActionResult<IReadOnlyList<PermissionTargetBranchOptionDto>>> GetTargetBranches(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return RamshaResult(await targetResolverService.GetBranchesAsync(companyId, cancellationToken));
    }
    /// <summary>
    /// Resolves server-side metadata and the canonical <c>ProviderKey</c> for
    /// <c>U</c>, <c>R</c> (<c>roleId</c> -&gt; exact <c>RoleName</c>), <c>UC</c>, or <c>UCB</c>.
    /// </summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpPost("targets/resolve")]
    public async Task<ActionResult<ResolvedPermissionTargetDto>> ResolveTarget(
        [FromBody] ResolvePermissionTargetRequest request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return RamshaResult(await targetResolverService.ResolveAsync(request, cancellationToken));
    }
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet("audit-logs")]
    public async Task<ActionResult<IReadOnlyList<PermissionAuditLogDto>>> GetAuditLogs(
        [FromQuery] PermissionAuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return RamshaResult(await auditService.GetListAsync(filter, cancellationToken));
    }
    private static EffectivePermissionsRequest NormalizeScope(EffectivePermissionsRequest? request, Guid? headerCompanyId, Guid? headerBranchId)
        => new()
        {
            CompanyId = request?.CompanyId ?? headerCompanyId,
            // Explicit company selects its own branchless scope unless a branch was explicitly supplied.
            BranchId = request?.CompanyId.HasValue == true ? request.BranchId : request?.BranchId ?? headerBranchId,
            Permissions = request?.Permissions
        };

    private (Guid? CompanyId, Guid? BranchId, bool Invalid) ReadScopeHeaders()
    {
        Guid? companyId = null;
        if (Request.Headers.TryGetValue(CompanyHeader, out var companyValues) && companyValues.Count > 0)
        {
            if (companyValues.Count != 1 || !Guid.TryParse(companyValues[0], out var parsedCompany) || parsedCompany == Guid.Empty)
                return (null, null, true);
            companyId = parsedCompany;
        }
        Guid? branchId = null;
        if (Request.Headers.TryGetValue(BranchHeader, out var branchValues) && branchValues.Count > 0)
        {
            if (branchValues.Count != 1 || !Guid.TryParse(branchValues[0], out var parsedBranch) || parsedBranch == Guid.Empty)
                return (null, null, true);
            branchId = parsedBranch;
        }
        return (companyId, branchId, false);
    }
}
