namespace Ramsha.Account.Contracts;

/// <summary>
/// Application service contract for user registration, email confirmation, and password reset.
/// </summary>
public interface IRamshaAccountService<TRegisterDto> : IRamshaAccountServiceBase
    where TRegisterDto : RamshaRegisterDto, new()
{
    /// <summary>Registers a new account using <paramref name="registerDto"/>.</summary>
    Task<IRamshaResult> RegisterAsync(TRegisterDto registerDto);

    /// <summary>Confirms a user's email address with the supplied token.</summary>
    Task<IRamshaResult> ConfirmEmailAsync(string email, string token);

    /// <summary>Resets a user's password with the supplied reset token.</summary>
    Task<IRamshaResult> ResetPasswordAsync(string username, string token, string newPassword);
}

/// <summary>
/// Non-generic marker interface for account application services.
/// </summary>
public interface IRamshaAccountServiceBase
{
}
