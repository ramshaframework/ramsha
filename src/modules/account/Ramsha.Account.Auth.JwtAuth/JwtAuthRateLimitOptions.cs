using Microsoft.Extensions.Options;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>Configures in-process rate limits for JWT authentication and refresh requests.</summary>
public sealed class JwtAuthRateLimitOptions
{
    /// <summary>Gets or sets whether rate limiting is enabled.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets login attempts allowed per client address in one window.</summary>
    public int LoginPermitLimit { get; set; } = 10;

    /// <summary>Gets or sets login attempts allowed per normalized username in one window.</summary>
    public int LoginPerUserPermitLimit { get; set; } = 10;

    /// <summary>Gets or sets the login window for address and username limits.</summary>
    public TimeSpan LoginWindow { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Gets or sets refresh attempts allowed per client address in one window.</summary>
    public int RefreshPermitLimit { get; set; } = 30;

    /// <summary>Gets or sets the refresh window.</summary>
    public TimeSpan RefreshWindow { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Validates permit counts and window durations.</summary>
    public void Validate()
    {
        if (LoginPermitLimit <= 0) throw new ArgumentOutOfRangeException(nameof(LoginPermitLimit));
        if (LoginPerUserPermitLimit <= 0) throw new ArgumentOutOfRangeException(nameof(LoginPerUserPermitLimit));
        if (RefreshPermitLimit <= 0) throw new ArgumentOutOfRangeException(nameof(RefreshPermitLimit));
        if (LoginWindow <= TimeSpan.Zero || LoginWindow > TimeSpan.FromDays(30)) throw new ArgumentOutOfRangeException(nameof(LoginWindow));
        if (RefreshWindow <= TimeSpan.Zero || RefreshWindow > TimeSpan.FromDays(30)) throw new ArgumentOutOfRangeException(nameof(RefreshWindow));
    }
}

internal sealed class JwtAuthRateLimitOptionsValidator : IValidateOptions<JwtAuthRateLimitOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtAuthRateLimitOptions options)
    {
        try
        {
            options.Validate();
            return ValidateOptionsResult.Success;
        }
        catch (ArgumentException error)
        {
            return ValidateOptionsResult.Fail(error.Message);
        }
    }
}
