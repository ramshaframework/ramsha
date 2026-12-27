using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace Ramsha.Account.Auth.JwtAuth;

/// <summary>
/// Generates cryptographically random refresh tokens with configured expiration timestamps.
/// </summary>
public class RefreshTokenGenerator(IOptionsSnapshot<RamshaRefreshTokenOptions> options)
{
    /// <summary>Generates a new base64-encoded refresh token and UTC expiration.</summary>
    public RefreshTokenInfo Generate()
    {
        options.Value.Validate();
        var randomNumber = new byte[32];
        using var randomNumberGenerator = RandomNumberGenerator.Create();
        randomNumberGenerator.GetBytes(randomNumber);
        return new RefreshTokenInfo(Convert.ToBase64String(randomNumber), DateTime.UtcNow.Add(options.Value.Expiration));
    }
}
