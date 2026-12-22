using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Api;

/// <summary>
/// Generic HTTP API controller for managing identity roles.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ControllerName("roles")]
public class RamshaIdentityRoleController<TDto, TCreateDto, TUpdateDto, TId>(
    IRamshaIdentityRoleService<TDto, TCreateDto, TUpdateDto, TId> roleService) : RamshaApiController
    where TId : IEquatable<TId>
    where TCreateDto : CreateRamshaIdentityRoleDto
    where TUpdateDto : UpdateRamshaIdentityRoleDto
    where TDto : RamshaIdentityRoleDto
{
    /// <summary>Gets a single role by identifier.</summary>
    [Authorize(Policy = IdentityPermissions.Roles.Default)]
    [HttpGet("{id}")]
    public async Task<ActionResult<TDto>> Get(TId id)
        => RamshaResult(await UnitOfWork(() => roleService.Get(id)));

    /// <summary>Lists all roles.</summary>
    [Authorize(Policy = IdentityPermissions.Roles.Default)]
    [HttpGet]
    public async Task<ActionResult<List<TDto>>> GetList()
        => RamshaResult(await UnitOfWork(() => roleService.GetList()));

    /// <summary>Creates a new role.</summary>
    [Authorize(Policy = IdentityPermissions.Roles.Create)]
    [HttpPost]
    public async Task<ActionResult<string>> Create(TCreateDto createDto)
        => RamshaResult(await UnitOfWork(() => roleService.Create(createDto)));

    /// <summary>Updates an existing role.</summary>
    [Authorize(Policy = IdentityPermissions.Roles.Update)]
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(TId id, TUpdateDto updateDto)
        => RamshaResult(await UnitOfWork(() => roleService.Update(id, updateDto)));

    /// <summary>Deletes a non-system role.</summary>
    [Authorize(Policy = IdentityPermissions.Roles.Delete)]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(TId id)
        => RamshaResult(await UnitOfWork(() => roleService.Delete(id)));
}
