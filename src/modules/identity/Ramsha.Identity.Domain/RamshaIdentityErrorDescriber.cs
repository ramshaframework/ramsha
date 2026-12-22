using Microsoft.AspNetCore.Identity;

namespace Ramsha.Identity.Domain;

/// <summary>No culture or database access during Identity validation; render at the response boundary.</summary>
public sealed class RamshaIdentityErrorDescriber : IdentityErrorDescriber
{
    /// <inheritdoc />
    public override IdentityError DefaultError()
        => LocalizedIdentityError.Create(nameof(DefaultError), "Identity:Validation:DefaultError", "An unexpected Identity error occurred.");

    /// <inheritdoc />
    public override IdentityError ConcurrencyFailure()
        => LocalizedIdentityError.Create(nameof(ConcurrencyFailure), "Identity:Validation:ConcurrencyFailure", "The account was changed by another request. Reload and retry.");

    /// <inheritdoc />
    public override IdentityError PasswordMismatch()
        => LocalizedIdentityError.Create(nameof(PasswordMismatch), "Identity:Validation:PasswordMismatch", "Incorrect password.");

    /// <inheritdoc />
    public override IdentityError InvalidToken()
        => LocalizedIdentityError.Create(nameof(InvalidToken), "Identity:Validation:InvalidToken", "Invalid token.");

    /// <inheritdoc />
    public override IdentityError LoginAlreadyAssociated()
        => LocalizedIdentityError.Create(nameof(LoginAlreadyAssociated), "Identity:Validation:LoginAlreadyAssociated", "This external login is already linked to an account.");

    /// <inheritdoc />
    public override IdentityError InvalidUserName(string? userName)
        => LocalizedIdentityError.Create(nameof(InvalidUserName), "Identity:Validation:InvalidUserName", "Username {0} is invalid.", userName);

    /// <inheritdoc />
    public override IdentityError InvalidEmail(string? email)
        => LocalizedIdentityError.Create(nameof(InvalidEmail), "Identity:Validation:InvalidEmail", "Email {0} is invalid.", email);

    /// <inheritdoc />
    public override IdentityError DuplicateUserName(string userName)
        => LocalizedIdentityError.Create(nameof(DuplicateUserName), "Identity:Validation:DuplicateUserName", "Username {0} is already taken.", userName);

    /// <inheritdoc />
    public override IdentityError DuplicateEmail(string email)
        => LocalizedIdentityError.Create(nameof(DuplicateEmail), "Identity:Validation:DuplicateEmail", "Email {0} is already taken.", email);

    /// <inheritdoc />
    public override IdentityError InvalidRoleName(string? role)
        => LocalizedIdentityError.Create(nameof(InvalidRoleName), "Identity:Validation:InvalidRoleName", "Role name {0} is invalid.", role);

    /// <inheritdoc />
    public override IdentityError DuplicateRoleName(string role)
        => LocalizedIdentityError.Create(nameof(DuplicateRoleName), "Identity:Validation:DuplicateRoleName", "Role name {0} is already taken.", role);

    /// <inheritdoc />
    public override IdentityError UserAlreadyHasPassword()
        => LocalizedIdentityError.Create(nameof(UserAlreadyHasPassword), "Identity:Validation:UserAlreadyHasPassword", "The user already has a password.");

    /// <inheritdoc />
    public override IdentityError UserLockoutNotEnabled()
        => LocalizedIdentityError.Create(nameof(UserLockoutNotEnabled), "Identity:Validation:UserLockoutNotEnabled", "Lockout is not enabled for this user.");

    /// <inheritdoc />
    public override IdentityError UserAlreadyInRole(string role)
        => LocalizedIdentityError.Create(nameof(UserAlreadyInRole), "Identity:Validation:UserAlreadyInRole", "User is already in role {0}.", role);

    /// <inheritdoc />
    public override IdentityError UserNotInRole(string role)
        => LocalizedIdentityError.Create(nameof(UserNotInRole), "Identity:Validation:UserNotInRole", "User is not in role {0}.", role);

    /// <inheritdoc />
    public override IdentityError PasswordTooShort(int length)
        => LocalizedIdentityError.Create(nameof(PasswordTooShort), "Identity:Validation:PasswordTooShort", "Passwords must be at least {0} characters.", length);

    /// <inheritdoc />
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars)
        => LocalizedIdentityError.Create(nameof(PasswordRequiresUniqueChars), "Identity:Validation:PasswordRequiresUniqueChars", "Passwords must use at least {0} different characters.", uniqueChars);

    /// <inheritdoc />
    public override IdentityError PasswordRequiresNonAlphanumeric()
        => LocalizedIdentityError.Create(nameof(PasswordRequiresNonAlphanumeric), "Identity:Validation:PasswordRequiresNonAlphanumeric", "Passwords must have at least one non-alphanumeric character.");

    /// <inheritdoc />
    public override IdentityError PasswordRequiresDigit()
        => LocalizedIdentityError.Create(nameof(PasswordRequiresDigit), "Identity:Validation:PasswordRequiresDigit", "Passwords must have at least one digit.");

    /// <inheritdoc />
    public override IdentityError PasswordRequiresLower()
        => LocalizedIdentityError.Create(nameof(PasswordRequiresLower), "Identity:Validation:PasswordRequiresLower", "Passwords must have at least one lowercase letter.");

    /// <inheritdoc />
    public override IdentityError PasswordRequiresUpper()
        => LocalizedIdentityError.Create(nameof(PasswordRequiresUpper), "Identity:Validation:PasswordRequiresUpper", "Passwords must have at least one uppercase letter.");

    /// <inheritdoc />
    public override IdentityError RecoveryCodeRedemptionFailed()
        => LocalizedIdentityError.Create(nameof(RecoveryCodeRedemptionFailed), "Identity:Validation:RecoveryCodeRedemptionFailed", "The recovery code is invalid.");
}
