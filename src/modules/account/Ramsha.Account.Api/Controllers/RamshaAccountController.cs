using Microsoft.AspNetCore.Mvc;
using Ramsha.Account.Contracts;
using Ramsha.AspNetCore.Mvc;

namespace Ramsha.Account.Api;

/// <summary>
/// Generic API controller exposing account registration, password reset, and email confirmation endpoints.
/// </summary>
[Area("account")]
[ControllerName("account")]
public class RamshaAccountController<TRegisterDto>(IRamshaAccountService<TRegisterDto> accountService)
    : RamshaApiController
    where TRegisterDto : RamshaRegisterDto, new()
{
    /// <summary>Registers a new user account.</summary>
    [HttpPost("register")]
    public async Task<ActionResult> Register(TRegisterDto registerDto)
        => await UnitOfWork(async () => RamshaResult(await accountService.RegisterAsync(registerDto)));

    /// <summary>Resets a user's password using a reset token.</summary>
    [HttpPost("reset-password")]
    public async Task<ActionResult> ResetPassword(string userName, string token, string newPassword)
        => RamshaResult(await accountService.ResetPasswordAsync(userName, token, newPassword));

    /// <summary>Confirms a user's email address using a confirmation token.</summary>
    [HttpPost("confirm-email")]
    public async Task<ActionResult> ConfirmEmail(string email, string token)
        => RamshaResult(await accountService.ConfirmEmailAsync(email, token));
}
