using Microsoft.AspNetCore.Authorization;

using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Contracts;

namespace Ramsha.Identity.Api;

[Authorize(Policy = IdentityApiPolicies.Management)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ControllerName("users")]
public class RamshaIdentityUserController<TDto, TCreateDto, TUpdateDto, TId>(IRamshaIdentityUserService<TDto, TCreateDto, TUpdateDto, TId> userService) : RamshaApiController
where TCreateDto : CreateRamshaIdentityUserDto
where TUpdateDto : UpdateRamshaIdentityUserDto
where TDto : RamshaIdentityUserDto
{

  [HttpGet("{id}")]
  public async Task<ActionResult<TDto>> Get(TId id)
  => RamshaResult(await UnitOfWork(() => userService.Get(id)));

  [HttpGet]
  public async Task<ActionResult<List<TDto>>> GetList()
  => RamshaResult(await UnitOfWork(() => userService.GetList()));

  [HttpPost]
  public async Task<ActionResult<string>> Create(TCreateDto createDto)
  => RamshaResult(await UnitOfWork(() => userService.Create(createDto)));

  [HttpPut("{id}")]
  public async Task<ActionResult> Update(TId id, TUpdateDto updateDto)
   => RamshaResult(await UnitOfWork(() => userService.Update(id, updateDto)));

  [HttpDelete("{id}")]
  public async Task<ActionResult> Delete(TId id)
    => RamshaResult(await UnitOfWork(() => userService.Delete(id)));

  // roles
  [HttpPost("{id}/roles/{roleName}")]
  public async Task<ActionResult> AddToRole(TId id, string roleName)
    => RamshaResult(await UnitOfWork(() => userService.AddToRoleAsync(id, roleName)));


  [HttpDelete("{id}/roles/{roleName}")]
  public async Task<ActionResult> RemoveFromRole(TId id, string roleName)
    => RamshaResult(await UnitOfWork(() => userService.RemoveFromRoleAsync(id, roleName)));


  [HttpPut("{id}/roles")]
  public async Task<ActionResult> SetRoles(TId id, List<string> roles)
    => RamshaResult(await UnitOfWork(() => userService.SetRolesAsync(id, roles)));


  [HttpGet("{id}/roles")]
  public async Task<ActionResult<List<string>>> GetRoles(TId id)
    => RamshaResult(await UnitOfWork(() => userService.GetRolesAsync(id)));


  //password
  [HttpPost("{id}/password/change")]
  public async Task<ActionResult> ChangePassword(TId id, [FromBody] ChangeIdentityUserPasswordRequest request)
   => RamshaResult(await UnitOfWork(() => userService.ChangePasswordAsync(id, request.OldPassword, request.NewPassword)));


  [HttpPost("{id}/password/set")]
  public async Task<ActionResult> SetPassword(TId id, [FromBody] SetIdentityUserPasswordRequest request)
   => RamshaResult(await UnitOfWork(() => userService.SetPasswordAsync(id, request.Password)));


  //email and user
  [HttpPost("{id}/email/set")]
  public async Task<ActionResult> SetEmail(TId id, [FromBody] SetIdentityUserEmailRequest request)
   => RamshaResult(await UnitOfWork(() => userService.SetEmailAsync(id, request.Email)));

  [HttpPost("{id}/username/set")]
  public async Task<ActionResult> SetUsername(TId id, [FromBody] SetIdentityUserNameRequest request)
   => RamshaResult(await UnitOfWork(() => userService.SetUserNameAsync(id, request.UserName)));


  //token
  [HttpPost("{id}/lockout")]
  public async Task<ActionResult> SetLockout(TId id, [FromBody] SetIdentityUserLockoutRequest request)
   => RamshaResult(await UnitOfWork(() => userService.SetLockoutAsync(id, request.End)));


  [HttpPost("{id}/unlock")]
  public async Task<ActionResult> Unlock(TId id)
=> RamshaResult(await UnitOfWork(() => userService.UnlockAsync(id)));


}
