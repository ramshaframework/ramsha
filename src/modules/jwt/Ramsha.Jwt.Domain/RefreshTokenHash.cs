using System.Security.Cryptography;
using System.Text;

namespace Ramsha.Jwt.Domain;

/// <summary>Versioned SHA-256 storage format for opaque refresh tokens.</summary>
public static class RefreshTokenHash
{
    /// <summary>Prefix distinguishing hashed values from legacy plaintext tokens.</summary>
    public const string Prefix = "sha256:";

    /// <summary>Length of the hexadecimal SHA-256 digest.</summary>
    public const int DigestLength = 64;

    /// <summary>Hashes a bearer token using UTF-8 and SHA-256; the input is never returned.</summary>
    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Prefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    /// <summary>Returns whether a stored value uses the supported digest format.</summary>
    public static bool IsHash(string? value)
    {
        if (value is null || value.Length != Prefix.Length + DigestLength || !value.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        for (var index = Prefix.Length; index < value.Length; index++)
        {
            var character = value[index];
            if (!(character is >= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Compares a stored digest or legacy plaintext value to a presented bearer token.</summary>
    public static bool Matches(string? stored, string token)
    {
        if (string.IsNullOrEmpty(stored) || string.IsNullOrWhiteSpace(token) || IsHash(token))
        {
            return false;
        }

        if (IsHash(stored))
        {
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(stored[Prefix.Length..]),
                SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(token));
    }
}
