using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ramsha.Identity.Domain;

namespace Ramsha.Identity.AspNetCore;

/// <summary>Refreshes policy for each sign-in attempt, sharing its snapshot with
/// nested UserManager lockout/password operations.</summary>
public class RamshaSignInManager<TUser>(
    UserManager<TUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<TUser> claimsFactory,
    IOptions<IdentityOptions> options,
    ILogger<SignInManager<TUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<TUser> confirmation,
    IdentityPolicyExecutor policies)
    : SignInManager<TUser>(userManager, contextAccessor, claimsFactory, options, logger, schemes, confirmation)
    where TUser : class
{
    /// <summary>Executes <paramref name="action"/> using a fresh operation-scoped identity policy snapshot.</summary>
    protected Task<T> WithPolicyAsync<T>(Func<Task<T>> action)
        => policies.RunAsync(async snapshot =>
        {
            var previous = Options;
            Options = snapshot;
            try
            {
                return await action();
            }
            finally
            {
                Options = previous;
            }
        });

    /// <inheritdoc />
    public override Task<bool> CanSignInAsync(TUser user)
        => WithPolicyAsync(() => base.CanSignInAsync(user));

    /// <inheritdoc />
    public override Task<SignInResult> PasswordSignInAsync(TUser user, string password, bool isPersistent, bool lockoutOnFailure)
        => WithPolicyAsync(() => base.PasswordSignInAsync(user, password, isPersistent, lockoutOnFailure));

    /// <inheritdoc />
    public override Task<SignInResult> PasswordSignInAsync(string userName, string password, bool isPersistent, bool lockoutOnFailure)
        => WithPolicyAsync(() => base.PasswordSignInAsync(userName, password, isPersistent, lockoutOnFailure));

    /// <inheritdoc />
    public override Task<SignInResult> CheckPasswordSignInAsync(TUser user, string password, bool lockoutOnFailure)
        => WithPolicyAsync(() => base.CheckPasswordSignInAsync(user, password, lockoutOnFailure));

    /// <inheritdoc />
    public override Task<SignInResult> ExternalLoginSignInAsync(string loginProvider, string providerKey, bool isPersistent, bool bypassTwoFactor)
        => WithPolicyAsync(() => base.ExternalLoginSignInAsync(loginProvider, providerKey, isPersistent, bypassTwoFactor));

    /// <inheritdoc />
    public override Task<SignInResult> TwoFactorRecoveryCodeSignInAsync(string recoveryCode)
        => WithPolicyAsync(() => base.TwoFactorRecoveryCodeSignInAsync(recoveryCode));

    /// <inheritdoc />
    public override Task<SignInResult> TwoFactorAuthenticatorSignInAsync(string code, bool isPersistent, bool rememberClient)
        => WithPolicyAsync(() => base.TwoFactorAuthenticatorSignInAsync(code, isPersistent, rememberClient));

    /// <inheritdoc />
    public override Task<SignInResult> TwoFactorSignInAsync(string provider, string code, bool isPersistent, bool rememberClient)
        => WithPolicyAsync(() => base.TwoFactorSignInAsync(provider, code, isPersistent, rememberClient));

    /// <inheritdoc />
    public override Task<SignInResult> PasskeySignInAsync(string credentialJson)
        => WithPolicyAsync(() => base.PasskeySignInAsync(credentialJson));
}
