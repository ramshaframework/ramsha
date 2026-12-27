using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>JWT operations protected by the account rate limiter.</summary>
public enum JwtAuthRateLimitOperation
{
    /// <summary>Password authentication.</summary>
    Authenticate,

    /// <summary>Refresh-token exchange.</summary>
    Refresh
}

/// <summary>Outcome of a JWT rate-limit check.</summary>
public sealed record JwtAuthRateLimitResult(bool Allowed, string? Partition = null, TimeSpan? RetryAfter = null);

/// <summary>In-process fixed-window rate limiter for login and refresh, partitioned by address and login username.</summary>
public sealed class JwtAuthRateLimiter : IDisposable
{
    private readonly JwtAuthRateLimitOptions _options;
    private readonly ILogger<JwtAuthRateLimiter> _logger;
    private readonly PartitionedRateLimiter<string> _limiter;

    /// <summary>Initializes a singleton limiter from validated options.</summary>
    public JwtAuthRateLimiter(IOptions<JwtAuthRateLimitOptions> options, ILogger<JwtAuthRateLimiter> logger)
    {
        _options = options.Value;
        _options.Validate();
        _logger = logger;
        _limiter = PartitionedRateLimiter.Create<string, string>(key =>
        {
            var login = key.StartsWith("login:", StringComparison.Ordinal);
            var user = key.StartsWith("login:user:", StringComparison.Ordinal);
            return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = login ? user ? _options.LoginPerUserPermitLimit : _options.LoginPermitLimit : _options.RefreshPermitLimit,
                Window = login ? _options.LoginWindow : _options.RefreshWindow,
                QueueLimit = 0,
                AutoReplenishment = true
            });
        });
    }

    /// <summary>Attempts to acquire an address permit and, for login, a normalized username permit.</summary>
    public async Task<JwtAuthRateLimitResult> AcquireAsync(
        HttpContext context, JwtAuthRateLimitOperation operation, string? username = null, CancellationToken cancellationToken = default)
    {
        var address = await AcquireAddressAsync(context, operation, cancellationToken);
        return address.Allowed ? await AcquireUserAsync(operation, username, cancellationToken) : address;
    }

    /// <summary>Attempts to acquire only the client-address permit.</summary>
    public async Task<JwtAuthRateLimitResult> AcquireAddressAsync(
        HttpContext context, JwtAuthRateLimitOperation operation, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled) return new(true);
        var login = operation == JwtAuthRateLimitOperation.Authenticate;
        var prefix = login ? "login" : "refresh";
        var address = Address(context.Connection.RemoteIpAddress);
        var lease = await _limiter.AcquireAsync($"{prefix}:ip:{address}", 1, cancellationToken);
        using (lease)
        {
            return lease.IsAcquired ? new(true) : Rejected(operation, "address", lease, login ? _options.LoginWindow : _options.RefreshWindow);
        }
    }

    /// <summary>Attempts to acquire only the normalized username permit for login.</summary>
    public async Task<JwtAuthRateLimitResult> AcquireUserAsync(
        JwtAuthRateLimitOperation operation, string? username, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || operation != JwtAuthRateLimitOperation.Authenticate || string.IsNullOrWhiteSpace(username)) return new(true);
        var normalized = NormalizeUsername(username);
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        var lease = await _limiter.AcquireAsync($"login:user:{key}", 1, cancellationToken);
        using (lease)
        {
            return lease.IsAcquired ? new(true) : Rejected(operation, "account", lease, _options.LoginWindow);
        }
    }

    private JwtAuthRateLimitResult Rejected(JwtAuthRateLimitOperation operation, string partition, RateLimitLease lease, TimeSpan fallback)
    {
        var retry = lease.TryGetMetadata(MetadataName.RetryAfter, out var value) && value > TimeSpan.Zero ? value : fallback;
        _logger.LogWarning(JwtAuthSecurityEvents.RateLimited, "JWT {Operation} rate limit exceeded ({Partition}).", operation, partition);
        return new(false, partition, retry);
    }

    private static string NormalizeUsername(string username)
    {
        var normalized = username.Trim();
        try
        {
            normalized = normalized.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Invalid UTF-16 still receives a deterministic, case-insensitive partition.
        }

        return normalized.ToUpperInvariant();
    }

    private static string Address(IPAddress? address)
        => address is null ? "unknown" : (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();

    /// <inheritdoc />
    public void Dispose() => _limiter.Dispose();
}
