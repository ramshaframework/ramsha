using Microsoft.Extensions.Options;

namespace Ramsha.Jwt.Persistence;

/// <summary>Controls periodic refresh-token cleanup and legacy token migration.</summary>
public sealed class RefreshTokenMaintenanceOptions
{
    /// <summary>Gets or sets whether background maintenance is enabled.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets whether maintenance runs once when the host starts.</summary>
    public bool RunOnStartup { get; set; } = true;

    /// <summary>Gets or sets the interval between maintenance runs.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Gets or sets how long expired or revoked tokens are retained for replay detection and auditing.</summary>
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Gets or sets the maximum rows processed per repository batch.</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>Validates interval, retention and batch size.</summary>
    public void Validate()
    {
        if (Interval <= TimeSpan.Zero || Interval > TimeSpan.FromDays(30)) throw new ArgumentOutOfRangeException(nameof(Interval));
        if (Retention < TimeSpan.Zero || Retention > TimeSpan.FromDays(3650)) throw new ArgumentOutOfRangeException(nameof(Retention));
        if (BatchSize <= 0 || BatchSize > 10000) throw new ArgumentOutOfRangeException(nameof(BatchSize));
    }
}

internal sealed class RefreshTokenMaintenanceOptionsValidator : IValidateOptions<RefreshTokenMaintenanceOptions>
{
    public ValidateOptionsResult Validate(string? name, RefreshTokenMaintenanceOptions options)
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
