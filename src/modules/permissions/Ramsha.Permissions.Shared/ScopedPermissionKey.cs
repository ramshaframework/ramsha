using System.Globalization;

namespace Ramsha.Permissions.Shared;

/// <summary>
/// Single authoritative backend codec for permission provider keys.
/// The frontend must never assemble composite keys for <c>UC</c> or <c>UCB</c>.
/// Keys for <c>R</c> preserve exact <c>RoleName</c> casing without normalization
/// so existing role grants remain intact.
/// </summary>
public static class ScopedPermissionKey
{
    private const string UserPrefix = "user:";
    private const string CompanyPrefix = "company:";
    private const string BranchPrefix = "branch:";
    private const char SegmentSeparator = '|';

    /// <summary>Formats a canonical lowercase hyphenated GUID key for provider <c>U</c>.</summary>
    public static string BuildUser(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId must not be empty.", nameof(userId));
        }

        return FormatGuid(userId);
    }

    /// <summary>Validates and returns the exact stored role name for provider <c>R</c>.</summary>
    public static string BuildRole(string roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            throw new ArgumentException("RoleName must not be empty.", nameof(roleName));
        }

        // Preserve exact stored role name (no casing/normalization changes).
        return roleName;
    }

    /// <summary>Builds a canonical composite key for provider <c>UC</c>.</summary>
    public static string BuildUserCompany(Guid userId, Guid companyId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId must not be empty.", nameof(userId));
        }

        if (companyId == Guid.Empty)
        {
            throw new ArgumentException("CompanyId must not be empty.", nameof(companyId));
        }

        return $"{UserPrefix}{FormatGuid(userId)}{SegmentSeparator}{CompanyPrefix}{FormatGuid(companyId)}";
    }

    /// <summary>Builds a canonical composite key for provider <c>UCB</c>.</summary>
    public static string BuildUserCompanyBranch(Guid userId, Guid companyId, Guid branchId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("UserId must not be empty.", nameof(userId));
        }

        if (companyId == Guid.Empty)
        {
            throw new ArgumentException("CompanyId must not be empty.", nameof(companyId));
        }

        if (branchId == Guid.Empty)
        {
            throw new ArgumentException("BranchId must not be empty.", nameof(branchId));
        }

        return $"{UserPrefix}{FormatGuid(userId)}{SegmentSeparator}{CompanyPrefix}{FormatGuid(companyId)}{SegmentSeparator}{BranchPrefix}{FormatGuid(branchId)}";
    }

    /// <summary>
    /// Parses a <c>U</c> provider key. Requires an exact canonical lowercase
    /// hyphenated GUID (<c>D</c> format) or accepts standard non-empty GUID when
    /// reading legacy user keys if <paramref name="requireCanonical"/> is false.
    /// </summary>
    public static bool TryParseUser(string? providerKey, out Guid userId, bool requireCanonical = false)
    {
        userId = Guid.Empty;
        if (string.IsNullOrEmpty(providerKey))
        {
            return false;
        }

        if (!Guid.TryParseExact(providerKey, "D", out var parsed) || parsed == Guid.Empty)
        {
            return false;
        }

        if (requireCanonical && !string.Equals(providerKey, FormatGuid(parsed), StringComparison.Ordinal))
        {
            return false;
        }

        userId = parsed;
        return true;
    }

    /// <summary>
    /// Strictly parses a <c>UC</c> composite key of the exact form
    /// <c>user:{guid}|company:{guid}</c>. Rejects whitespace, extra segments,
    /// wrong order, empty GUIDs, or non-canonical casing so two keys can never alias.
    /// </summary>
    public static bool TryParseUserCompany(string? providerKey, out Guid userId, out Guid companyId)
    {
        userId = Guid.Empty;
        companyId = Guid.Empty;
        if (string.IsNullOrEmpty(providerKey))
        {
            return false;
        }

        var parts = providerKey.Split(SegmentSeparator);
        if (parts.Length != 2)
        {
            return false;
        }

        if (!TryParseSegment(parts[0], UserPrefix, out var parsedUser) ||
            !TryParseSegment(parts[1], CompanyPrefix, out var parsedCompany))
        {
            return false;
        }

        if (!string.Equals(providerKey, BuildUserCompany(parsedUser, parsedCompany), StringComparison.Ordinal))
        {
            return false;
        }

        userId = parsedUser;
        companyId = parsedCompany;
        return true;
    }

    /// <summary>
    /// Strictly parses a <c>UCB</c> composite key of the exact form
    /// <c>user:{guid}|company:{guid}|branch:{guid}</c>.
    /// </summary>
    public static bool TryParseUserCompanyBranch(
        string? providerKey,
        out Guid userId,
        out Guid companyId,
        out Guid branchId)
    {
        userId = Guid.Empty;
        companyId = Guid.Empty;
        branchId = Guid.Empty;
        if (string.IsNullOrEmpty(providerKey))
        {
            return false;
        }

        var parts = providerKey.Split(SegmentSeparator);
        if (parts.Length != 3)
        {
            return false;
        }

        if (!TryParseSegment(parts[0], UserPrefix, out var parsedUser) ||
            !TryParseSegment(parts[1], CompanyPrefix, out var parsedCompany) ||
            !TryParseSegment(parts[2], BranchPrefix, out var parsedBranch))
        {
            return false;
        }

        if (!string.Equals(
                providerKey,
                BuildUserCompanyBranch(parsedUser, parsedCompany, parsedBranch),
                StringComparison.Ordinal))
        {
            return false;
        }

        userId = parsedUser;
        companyId = parsedCompany;
        branchId = parsedBranch;
        return true;
    }

    /// <summary>Builds a length-prefixed composite key for provider <c>RC</c>.</summary>
    public static string BuildRoleCompany(string roleName, Guid companyId)
    {
        BuildRole(roleName);
        if (companyId == Guid.Empty)
        {
            throw new ArgumentException("CompanyId must not be empty.", nameof(companyId));
        }

        return $"role:{roleName.Length.ToString(CultureInfo.InvariantCulture)}:{roleName}|company:{FormatGuid(companyId)}";
    }

    /// <summary>Builds a length-prefixed composite key for provider <c>RCB</c>.</summary>
    public static string BuildRoleCompanyBranch(string roleName, Guid companyId, Guid branchId)
    {
        if (branchId == Guid.Empty)
        {
            throw new ArgumentException("BranchId must not be empty.", nameof(branchId));
        }

        return $"{BuildRoleCompany(roleName, companyId)}|branch:{FormatGuid(branchId)}";
    }

    /// <summary>Strictly parses a canonical <c>RC</c> composite key.</summary>
    public static bool TryParseRoleCompany(string? key, out string roleName, out Guid companyId)
    {
        roleName = "";
        companyId = Guid.Empty;
        if (!TrySplitRoleKey(key, out var role, out var parts) || parts.Length != 1 ||
            !TryParseSegment(parts[0], CompanyPrefix, out var company) || key != BuildRoleCompany(role, company))
        {
            return false;
        }

        roleName = role;
        companyId = company;
        return true;
    }

    /// <summary>Strictly parses a canonical <c>RCB</c> composite key.</summary>
    public static bool TryParseRoleCompanyBranch(string? key, out string roleName, out Guid companyId, out Guid branchId)
    {
        roleName = "";
        companyId = branchId = Guid.Empty;
        if (!TrySplitRoleKey(key, out var role, out var parts) || parts.Length != 2 ||
            !TryParseSegment(parts[0], CompanyPrefix, out var company) || !TryParseSegment(parts[1], BranchPrefix, out var branch) ||
            key != BuildRoleCompanyBranch(role, company, branch))
        {
            return false;
        }

        roleName = role;
        companyId = company;
        branchId = branch;
        return true;
    }

    // Length-prefix the exact UTF-16 role name rather than escaping it: delimiter-containing
    // names are unambiguous and even maximum-length Unicode names fit the existing key column.
    private static bool TrySplitRoleKey(string? key, out string role, out string[] scope)
    {
        role = "";
        scope = [];
        if (key is null || !key.StartsWith("role:", StringComparison.Ordinal))
        {
            return false;
        }

        var separator = key.IndexOf(':', 5);
        if (separator < 0 || !int.TryParse(key.AsSpan(5, separator - 5), NumberStyles.None, CultureInfo.InvariantCulture, out var length) ||
            length <= 0 || length > key.Length - separator - 2)
        {
            return false;
        }

        var end = separator + 1 + length;
        if (key[end] != '|')
        {
            return false;
        }

        role = key.Substring(separator + 1, length);
        if (string.IsNullOrWhiteSpace(role))
        {
            return false;
        }

        scope = key[(end + 1)..].Split(SegmentSeparator);
        return true;
    }

    private static bool TryParseSegment(string segment, string prefix, out Guid id)
    {
        id = Guid.Empty;
        if (!segment.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var raw = segment[prefix.Length..];
        if (!Guid.TryParseExact(raw, "D", out var parsed) || parsed == Guid.Empty)
        {
            return false;
        }

        if (!string.Equals(raw, FormatGuid(parsed), StringComparison.Ordinal))
        {
            return false;
        }

        id = parsed;
        return true;
    }

    private static string FormatGuid(Guid value)
        => value.ToString("D", CultureInfo.InvariantCulture).ToLowerInvariant();
}
