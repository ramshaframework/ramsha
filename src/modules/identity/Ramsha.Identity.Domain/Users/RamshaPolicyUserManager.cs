using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ramsha.Identity.Domain;

/// <summary>UserManager with operation-local, asynchronously resolved security policies.
/// Like EF-backed UserManager, instances are scoped and not thread-safe.</summary>
public class RamshaPolicyUserManager<TUser>(
    IUserStore<TUser> store, IOptions<IdentityOptions> options,
    IPasswordHasher<TUser> hasher, IEnumerable<IUserValidator<TUser>> userValidators,
    IEnumerable<IPasswordValidator<TUser>> passwordValidators, ILookupNormalizer normalizer,
    IdentityErrorDescriber errors, IServiceProvider services, ILogger<UserManager<TUser>> logger)
    : UserManager<TUser>(store, options, hasher, userValidators, passwordValidators, normalizer, errors, services, logger)
    where TUser : class
{
    protected Task<T> WithPolicyAsync<T>(Func<Task<T>> action)
        => services.GetRequiredService<IdentityPolicyExecutor>().RunAsync(async snapshot =>
        {
            var previous = Options;
            Options = snapshot;
            try { return await action(); }
            finally { Options = previous; }
        });

    public override Task<IdentityResult> CreateAsync(TUser user)
        => WithPolicyAsync(() => base.CreateAsync(user));

    public override Task<IdentityResult> CreateAsync(TUser user, string password)
        => WithPolicyAsync(() => base.CreateAsync(user, password));

    public override Task<IdentityResult> AddPasswordAsync(TUser user, string password)
        => WithPolicyAsync(() => base.AddPasswordAsync(user, password));

    /// <summary>Trusted administrative password replacement. Validate before changing the hash;
    /// never remove the old password before discovering that the new one is invalid.</summary>
    public virtual Task<IdentityResult> SetPasswordAsync(TUser user, string password)
        => WithPolicyAsync(async () =>
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(password);
            var result = await UpdatePasswordHash(user, password, validatePassword: true);
            return result.Succeeded ? await UpdateUserAsync(user) : result;
        });

    public override Task<IdentityResult> ChangePasswordAsync(TUser user, string currentPassword, string newPassword)
        => WithPolicyAsync(() => base.ChangePasswordAsync(user, currentPassword, newPassword));

    public override Task<IdentityResult> ResetPasswordAsync(TUser user, string token, string newPassword)
        => WithPolicyAsync(() => base.ResetPasswordAsync(user, token, newPassword));

    public override Task<IdentityResult> AccessFailedAsync(TUser user)
        => WithPolicyAsync(() => base.AccessFailedAsync(user));

    protected override Task<IdentityResult> UpdatePasswordHash(TUser user, string newPassword, bool validatePassword)
        => WithPolicyAsync(() => base.UpdatePasswordHash(user, newPassword, validatePassword));

    // All user validation paths (email/name, claims, roles, tokens, etc.) converge here.
    protected override Task<IdentityResult> UpdateUserAsync(TUser user)
        => WithPolicyAsync(() => base.UpdateUserAsync(user));
}
