using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ramsha.AspNetCore.Mvc;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Shared;

namespace Ramsha.Identity.Api;

/// <summary>
/// Generic HTTP API controller for managing identity users, roles, passwords, email, username, and lockout.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ControllerName("users")]
public class RamshaIdentityUserController<TDto, TCreateDto, TUpdateDto, TId>(
    IRamshaIdentityUserService<TDto, TCreateDto, TUpdateDto, TId> userService,
    IAuthorizationService authorization) : RamshaApiController
    where TCreateDto : CreateRamshaIdentityUserDto
    where TUpdateDto : UpdateRamshaIdentityUserDto
    where TDto : RamshaIdentityUserDto
{
    /// <summary>Queries users with server-side filtering and paging.</summary>
    [Authorize(Policy = IdentityPermissions.Users.Default)]
    [HttpGet("query")]
    [HttpGet("~/api/identity/users/query")]
    public async Task<ActionResult<PagedResultDto<TDto>>> Query([FromQuery] IdentityUserQuery query, CancellationToken cancellationToken)
        => RamshaResult(await UnitOfWork(() => userService.QueryAsync(query, cancellationToken)));

    /// <summary>Gets a single user by identifier.</summary>
    [Authorize(Policy = IdentityPermissions.Users.Default)]
    [HttpGet("{id}")]
    public async Task<ActionResult<TDto>> Get(TId id)
        => RamshaResult(await UnitOfWork(() => userService.Get(id)));

    /// <summary>Lists all users.</summary>
    [Authorize(Policy = IdentityPermissions.Users.Default)]
    [HttpGet]
    public async Task<ActionResult<List<TDto>>> GetList()
        => RamshaResult(await UnitOfWork(() => userService.GetList()));

    /// <summary>Creates a new user, enforcing <see cref="IdentityPermissions.Users.ManageRoles"/> when initial roles are supplied.</summary>
    [Authorize(Policy = IdentityPermissions.Users.Create)]
    [HttpPost]
    public async Task<ActionResult<string>> Create(TCreateDto createDto)
    {
        // Explicit role assignment is a separate capability, even when bundled with creation.
        // Check before starting the unit of work or creating any user.
        if (createDto.Roles is { Length: > 0 } &&
            !(await authorization.AuthorizeAsync(User, null, IdentityPermissions.Users.ManageRoles)).Succeeded)
        {
            return Forbid();
        }

        return RamshaResult(await UnitOfWork(() => userService.Create(createDto)));
    }

    /// <summary>Updates profile fields for an existing user.</summary>
    [Authorize(Policy = IdentityPermissions.Users.Update)]
    [HttpPut("{id}")]
    public async Task<ActionResult> Update(TId id, TUpdateDto updateDto)
        => RamshaResult(await UnitOfWork(() => userService.Update(id, updateDto)));

    /// <summary>Deletes a user.</summary>
    [Authorize(Policy = IdentityPermissions.Users.Delete)]
    [HttpDelete("{id}")]
    public async Task<ActionResult> Delete(TId id)
        => RamshaResult(await UnitOfWork(() => userService.Delete(id)));

    /// <summary>Assigns a global role to a user.</summary>
    [Authorize(Policy = IdentityPermissions.Users.ManageRoles)]
    [HttpPost("{id}/roles/{roleName}")]
    public async Task<ActionResult> AddToRole(TId id, string roleName)
        => RamshaResult(await UnitOfWork(() => userService.AddToRoleAsync(id, roleName)));

    /// <summary>Removes a global role from a user.</summary>
    [Authorize(Policy = IdentityPermissions.Users.ManageRoles)]
    [HttpDelete("{id}/roles/{roleName}")]
    public async Task<ActionResult> RemoveFromRole(TId id, string roleName)
        => RamshaResult(await UnitOfWork(() => userService.RemoveFromRoleAsync(id, roleName)));

    /// <summary>Replaces a user's global role assignments.</summary>
    [Authorize(Policy = IdentityPermissions.Users.ManageRoles)]
    [HttpPut("{id}/roles")]
    public async Task<ActionResult> SetRoles(TId id, List<string> roles)
        => RamshaResult(await UnitOfWork(() => userService.SetRolesAsync(id, roles)));

    /// <summary>Lists global role names assigned to a user.</summary>
    [Authorize(Policy = IdentityPermissions.Users.Default)]
    [HttpGet("{id}/roles")]
    public async Task<ActionResult<List<string>>> GetRoles(TId id)
        => RamshaResult(await UnitOfWork(() => userService.GetRolesAsync(id)));

    /// <summary>Changes a user's password after verifying the current password.</summary>
    [Authorize(Policy = IdentityPermissions.Users.ChangePassword)]
    [HttpPost("{id}/password/change")]
    public async Task<ActionResult> ChangePassword(TId id, [FromBody] ChangeIdentityUserPasswordRequest request)
        => RamshaResult(await UnitOfWork(() => userService.ChangePasswordAsync(id, request.OldPassword, request.NewPassword)));

    /// <summary>Administratively replaces a user's password.</summary>
    [Authorize(Policy = IdentityPermissions.Users.SetPassword)]
    [HttpPost("{id}/password/set")]
    public async Task<ActionResult> SetPassword(TId id, [FromBody] SetIdentityUserPasswordRequest request)
        => RamshaResult(await UnitOfWork(() => userService.SetPasswordAsync(id, request.Password)));

    /// <summary>Updates a user's email address.</summary>
    [Authorize(Policy = IdentityPermissions.Users.SetEmail)]
    [HttpPost("{id}/email/set")]
    public async Task<ActionResult> SetEmail(TId id, [FromBody] SetIdentityUserEmailRequest request)
        => RamshaResult(await UnitOfWork(() => userService.SetEmailAsync(id, request.Email)));

    /// <summary>Updates a user's username.</summary>
    [Authorize(Policy = IdentityPermissions.Users.SetUserName)]
    [HttpPost("{id}/username/set")]
    public async Task<ActionResult> SetUsername(TId id, [FromBody] SetIdentityUserNameRequest request)
        => RamshaResult(await UnitOfWork(() => userService.SetUserNameAsync(id, request.UserName)));

    /// <summary>Sets or clears a user's lockout expiration timestamp.</summary>
    [Authorize(Policy = IdentityPermissions.Users.ManageLockout)]
    [HttpPost("{id}/lockout")]
    public async Task<ActionResult> SetLockout(TId id, [FromBody] SetIdentityUserLockoutRequest request)
        => RamshaResult(await UnitOfWork(() => userService.SetLockoutAsync(id, request.End)));

    /// <summary>Unlocks a locked-out user.</summary>
    [Authorize(Policy = IdentityPermissions.Users.ManageLockout)]
    [HttpPost("{id}/unlock")]
    public async Task<ActionResult> Unlock(TId id)
        => RamshaResult(await UnitOfWork(() => userService.UnlockAsync(id)));
}
