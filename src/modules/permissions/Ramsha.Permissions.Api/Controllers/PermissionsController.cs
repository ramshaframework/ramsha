
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Shared;

namespace Ramsha.Permissions.Api;

[Authorize]
public class PermissionsController(IPermissionsService permissionsService) : RamshaApiController
{
    [HttpPost("{permissionName}")]
    public async Task<IActionResult> AssignAsync(string permissionName, string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.AssignAsync(permissionName, providerName, providerKey));
    }
    [HttpGet]
    public async Task<ActionResult<List<PermissionInfo>>> GetAllAsync(string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.GetAllAsync(providerName, providerKey));
    }
    [HttpGet("{permissionName}")]
    public async Task<ActionResult<PermissionInfo>> GetAsync(string permissionName, string providerName, string providerKey)
    {
        return RamshaResult(await permissionsService.GetAsync(permissionName, providerName, providerKey));

    }
    // Hosts must additionally restrict permission management to their administrator policy.
    [Authorize]
    [HttpPut]
    public async Task<IActionResult> UpdateAsync([FromBody] UpdatePermissionsRequest request,
        CancellationToken cancellationToken = default)
        => RamshaResult(await permissionsService.UpdateAsync(request, cancellationToken));

    [HttpDelete("{permissionName}")]
    public async Task<IActionResult> RevokeAsync(string permissionName, string providerName, string providerKey)
    => RamshaResult(await permissionsService.RevokeAsync(permissionName, providerName, providerKey));


    [HttpGet("providers")]
    public async Task<ActionResult<IReadOnlyList<PermissionProviderDto>>> GetProviders(CancellationToken cancellationToken = default)
        => Ok(await permissionsService.GetProvidersAsync(cancellationToken));

    [HttpGet("editor")]
    public async Task<ActionResult<PermissionEditorDto>> GetEditor(string providerName, string providerKey, CancellationToken cancellationToken = default)
        => Ok(await permissionsService.GetEditorAsync(providerName, providerKey, cancellationToken));

    [HttpGet("definitions")]
    public async Task<ActionResult<IReadOnlyList<PermissionDefinitionDto>>> GetDefinitions(CancellationToken cancellationToken = default)
    => Ok(await permissionsService.GetDefinitionsAsync(cancellationToken));
}
