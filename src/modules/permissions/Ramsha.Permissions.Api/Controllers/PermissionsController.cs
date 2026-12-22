using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Api;

/// <summary>
/// HTTP API for reading, editing, assigning, revoking, and inspecting effective permissions and management targets.
/// </summary>
[Authorize]
[Route("/api/permissions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PermissionsController(
    IPermissionsService permissionsService,
    IEffectivePermissionsService effectivePermissionsService,
    IPermissionTargetResolverService targetResolverService) : RamshaApiController
{
    private const string CompanyHeader = "X-Company-Id";
    private const string BranchHeader = "X-Branch-Id";

    /// <summary>Assigns a permission directly to the specified provider and key.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.UpdateAssignments)]
    [HttpPost("{permissionName}")]
    public async Task<IActionResult> AssignAsync(string permissionName, string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.AssignAsync(permissionName, providerName, providerKey));
    }

    /// <summary>Returns all permission assignments for the specified provider and key.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadAssignments)]
    [HttpGet]
    public async Task<ActionResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.GetAllAsync(providerName, providerKey));
    }

    /// <summary>Returns assignment state for a single permission on the specified provider and key.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadAssignments)]
    [HttpGet("{permissionName}")]
    public async Task<ActionResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.GetAsync(permissionName, providerName, providerKey));
    }

    /// <summary>Applies a batch of permission assignment updates for a single target.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.UpdateAssignments)]
    [HttpPut]
    public async Task<IActionResult> UpdateAsync(
        [FromBody] UpdatePermissionsRequest request,
        CancellationToken cancellationToken = default)
        => RamshaResult(await permissionsService.UpdateAsync(request, cancellationToken));

    /// <summary>Revokes a permission assignment from the specified provider and key.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.UpdateAssignments)]
    [HttpDelete("{permissionName}")]
    public async Task<IActionResult> RevokeAsync(string permissionName, string providerName, string providerKey)
        => RamshaResult(await permissionsService.RevokeAsync(permissionName, providerName, providerKey));

    /// <summary>Lists registered permission providers and their management availability.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet("providers")]
    public async Task<ActionResult<IReadOnlyList<PermissionProviderDto>>> GetProviders(CancellationToken cancellationToken = default)
        => Ok(await permissionsService.GetProvidersAsync(cancellationToken));

    /// <summary>Returns the grouped permission editor view model for a provider and key.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadAssignments)]
    [HttpGet("editor")]
    public async Task<ActionResult<PermissionEditorDto>> GetEditor(string providerName, string providerKey, CancellationToken cancellationToken = default)
        => Ok(await permissionsService.GetEditorAsync(providerName, providerKey, cancellationToken));

    /// <summary>Returns all registered permission definitions with localized metadata.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet("definitions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDefinitionDto>>> GetDefinitions(CancellationToken cancellationToken = default)
        => Ok(await permissionsService.GetDefinitionsAsync(cancellationToken));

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
        {
            return BadRequest(new { error = RamshaResults.Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidOrganizationScopeHeader).LocalizeForResponse(HttpContext).Message });
        }

        var result = await effectivePermissionsService.GetForCurrentUserAsync(
            NormalizeScope(request, headerCompanyId, headerBranchId),
            cancellationToken);
        return RamshaResult(result);
    }

    /// <summary>
    /// Returns the authenticated caller's effective permissions snapshot using query or header scope parameters.
    /// </summary>
    [HttpGet("effective")]
    public async Task<ActionResult<EffectivePermissionsSnapshotDto>> GetEffectiveGet(
        [FromQuery] Guid? companyId,
        [FromQuery] Guid? branchId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        var (headerCompanyId, headerBranchId, invalidHeader) = ReadScopeHeaders();
        if (invalidHeader)
        {
            return BadRequest(new { error = RamshaResults.Invalid().WithLocalizedMessage<RamshaPermissionsResource>(PermissionsMessageKeys.InvalidOrganizationScopeHeader).LocalizeForResponse(HttpContext).Message });
        }

        var request = companyId.HasValue || branchId.HasValue
            ? new EffectivePermissionsRequest { CompanyId = companyId, BranchId = branchId }
            : null;
        var result = await effectivePermissionsService.GetForCurrentUserAsync(
            NormalizeScope(request, headerCompanyId, headerBranchId),
            cancellationToken);
        return RamshaResult(result);
    }

    /// <summary>Returns selectable users, roles, and companies for the permission management UI.</summary>
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]
    [HttpGet("targets/options")]
    public async Task<ActionResult<PermissionTargetOptionsDto>> GetTargetOptions(
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store, no-cache";
        return RamshaResult(await targetResolverService.GetOptionsAsync(search, cancellationToken));
    }

    /// <summary>Returns accessible branches within <paramref name="companyId"/> for target selection.</summary>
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
            {
                return (null, null, true);
            }

            companyId = parsedCompany;
        }

        Guid? branchId = null;
        if (Request.Headers.TryGetValue(BranchHeader, out var branchValues) && branchValues.Count > 0)
        {
            if (branchValues.Count != 1 || !Guid.TryParse(branchValues[0], out var parsedBranch) || parsedBranch == Guid.Empty)
            {
                return (null, null, true);
            }

            branchId = parsedBranch;
        }

        return (companyId, branchId, false);
    }
}
