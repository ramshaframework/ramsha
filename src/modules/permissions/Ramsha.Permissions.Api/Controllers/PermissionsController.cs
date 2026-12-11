
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Api;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PermissionsController(IPermissionsService permissionsService) : RamshaApiController
{
    [PermissionManagementAuthorize(PermissionManagementOperation.UpdateAssignments)]
    [HttpPost("{permissionName}")]
    public async Task<IActionResult> AssignAsync(string permissionName, string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.AssignAsync(permissionName, providerName, providerKey));
    }
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadAssignments)]
    [HttpGet]
    public async Task<ActionResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.GetAllAsync(providerName, providerKey));
    }
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadAssignments)]
    [HttpGet("{permissionName}")]
    public async Task<ActionResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.GetAsync(permissionName, providerName, providerKey));

    }
    [PermissionManagementAuthorize(PermissionManagementOperation.UpdateAssignments)]
    [HttpPut]
    public async Task<IActionResult> UpdateAsync([FromBody] UpdatePermissionsRequest request,
        CancellationToken cancellationToken = default)
        => RamshaResult(await permissionsService.UpdateAsync(request, cancellationToken));
    [PermissionManagementAuthorize(PermissionManagementOperation.UpdateAssignments)]

    [HttpDelete("{permissionName}")]
    public async Task<IActionResult> RevokeAsync(string permissionName, string providerName, string providerKey)
    => RamshaResult(await permissionsService.RevokeAsync(permissionName, providerName, providerKey));
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]


    [HttpGet("providers")]
    public async Task<ActionResult<IReadOnlyList<PermissionProviderDto>>> GetProviders(CancellationToken cancellationToken = default)
        => Ok(await permissionsService.GetProvidersAsync(cancellationToken));
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadAssignments)]

    [HttpGet("editor")]
    public async Task<ActionResult<PermissionEditorDto>> GetEditor(string providerName, string providerKey, CancellationToken cancellationToken = default)
        => Ok(await permissionsService.GetEditorAsync(providerName, providerKey, cancellationToken));
    [PermissionManagementAuthorize(PermissionManagementOperation.ReadCatalog)]

    [HttpGet("definitions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDefinitionDto>>> GetDefinitions(CancellationToken cancellationToken = default)
    => Ok(await permissionsService.GetDefinitionsAsync(cancellationToken));
}
