using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Ramsha.Identity.Contracts;
using Ramsha.Identity.Shared;
using Ramsha.Settings;

namespace Ramsha.Identity.Domain;

/// <summary>
/// Resolves fresh <see cref="IdentityOptions"/> policy snapshots from the settings store.
/// </summary>
public interface IIdentityPolicyProvider
{
    /// <summary>Fresh policy for a new operation. Throws on missing/invalid settings;
    /// never silently falls back to old options after a read failure.</summary>
    Task<IdentityOptions> GetAsync();
}

/// <summary>
/// Default <see cref="IIdentityPolicyProvider"/> reading and validating all identity settings.
/// </summary>
public sealed class IdentityPolicyProvider(ISettingResolver resolver, IOptions<IdentityOptions> bootstrap)
    : IIdentityPolicyProvider
{
    /// <inheritdoc />
    public async Task<IdentityOptions> GetAsync()
    {
        var values = await resolver.ResolveManyAsync(IdentitySettingNames.All);
        foreach (var name in IdentitySettingNames.All)
        {
            if (!values.TryGetValue(name, out var value))
            {
                throw new InvalidOperationException($"Identity policy setting '{name}' is missing.");
            }

            IdentityPolicyRules.Validate(name, value);
        }

        T Read<T>(string name) => (T)values[name]!;
        var original = bootstrap.Value;
        // Only infrastructure options retain the bootstrap configuration. All
        // policy sections are newly allocated and fully populated from settings.
        return new IdentityOptions
        {
            ClaimsIdentity = original.ClaimsIdentity,
            Tokens = original.Tokens,
            Stores = original.Stores,
            Password = new PasswordOptions
            {
                RequiredLength = Read<int>(IdentitySettingNames.Password.RequiredLength),
                RequiredUniqueChars = Read<int>(IdentitySettingNames.Password.RequiredUniqueChars),
                RequireDigit = Read<bool>(IdentitySettingNames.Password.RequireDigit),
                RequireLowercase = Read<bool>(IdentitySettingNames.Password.RequireLowercase),
                RequireUppercase = Read<bool>(IdentitySettingNames.Password.RequireUppercase),
                RequireNonAlphanumeric = Read<bool>(IdentitySettingNames.Password.RequireNonAlphanumeric)
            },
            Lockout = new LockoutOptions
            {
                AllowedForNewUsers = Read<bool>(IdentitySettingNames.Lockout.AllowedForNewUsers),
                MaxFailedAccessAttempts = Read<int>(IdentitySettingNames.Lockout.MaxFailedAccessAttempts),
                DefaultLockoutTimeSpan = TimeSpan.FromMinutes(Read<double>(IdentitySettingNames.Lockout.DefaultLockoutMinutes))
            },
            SignIn = new SignInOptions
            {
                RequireConfirmedEmail = Read<bool>(IdentitySettingNames.SignIn.RequireConfirmedEmail),
                RequireConfirmedPhoneNumber = Read<bool>(IdentitySettingNames.SignIn.RequireConfirmedPhoneNumber),
                RequireConfirmedAccount = Read<bool>(IdentitySettingNames.SignIn.RequireConfirmedAccount)
            },
            User = new UserOptions
            {
                RequireUniqueEmail = Read<bool>(IdentitySettingNames.User.RequireUniqueEmail),
                AllowedUserNameCharacters = Read<string?>(IdentitySettingNames.User.AllowedUserNameCharacters)
            }
        };
    }
}

/// <summary>One async policy snapshot per logical operation, shared by nested
/// UserManager/SignInManager calls. No request-long or cross-request value cache.</summary>
public sealed class IdentityPolicyExecutor(IIdentityPolicyProvider policies)
{
    private readonly AsyncLocal<IdentityOptions?> _current = new();

    /// <summary>Runs <paramref name="action"/> under the active or freshly resolved policy snapshot.</summary>
    public async Task<T> RunAsync<T>(Func<IdentityOptions, Task<T>> action)
    {
        if (_current.Value is { } active)
        {
            return await action(active);
        }

        var snapshot = await policies.GetAsync();
        _current.Value = snapshot;
        try
        {
            return await action(snapshot);
        }
        finally
        {
            _current.Value = null;
        }
    }
}

internal static class IdentityPolicyRules
{
    internal static void Validate(string name, object? value)
    {
        var valid = name switch
        {
            IdentitySettingNames.Password.RequiredLength => value is int length && length is >= 1 and <= 1024,
            IdentitySettingNames.Password.RequiredUniqueChars => value is int count && count is >= 0 and <= 128,
            IdentitySettingNames.Lockout.MaxFailedAccessAttempts => value is int count && count is >= 1 and <= 1000,
            IdentitySettingNames.Lockout.DefaultLockoutMinutes => value is double minutes && double.IsFinite(minutes) && minutes > 0 && minutes <= 43200,
            IdentitySettingNames.User.AllowedUserNameCharacters => value is null || value is string chars && chars.Length <= 4096,
            _ => value is bool
        };
        if (!valid)
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaIdentityResource>(IdentityMessageKeys.InvalidIdentityPolicyValueFor, name);
        }
    }
}

/// <summary>
/// Validates that identity policy settings are mutated only globally (<c>G</c>) and satisfy value bounds.
/// </summary>
public sealed class IdentitySettingValueValidator : ISettingValueValidator
{
    /// <inheritdoc />
    public Task ValidateAsync(SettingDefinition definition, object value, string providerName, string? providerKey)
    {
        if (!IdentitySettingNames.All.Contains(definition.Name, StringComparer.Ordinal))
        {
            return Task.CompletedTask;
        }

        if (providerName != "G")
        {
            throw new RamshaErrorException((RamshaResultStatus)400).WithLocalizedMessage<RamshaIdentityResource>(IdentityMessageKeys.IdentityPoliciesCanOnlyBeManagedGloballyG);
        }

        IdentityPolicyRules.Validate(definition.Name, value);
        return Task.CompletedTask;
    }
}
