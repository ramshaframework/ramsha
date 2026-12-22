namespace Ramsha.Organization.Shared;

/// <summary>
/// Canonical storage keys; never derive the management target from ambient scope.
/// </summary>
public static class OrganizationSettingProviderKeys
{
    /// <summary>Formats a canonical company setting provider key.</summary>
    public static string BuildCompanyKey(Guid companyId) => Valid(companyId).ToString("D");

    /// <summary>Formats a canonical branch setting provider key (<c>{companyId}:{branchId}</c>).</summary>
    public static string BuildBranchKey(Guid companyId, Guid branchId)
        => $"{BuildCompanyKey(companyId)}:{Valid(branchId):D}";

    /// <summary>Parses and validates a company setting provider key.</summary>
    public static Guid ParseCompanyKey(string? key)
    {
        if (!Guid.TryParse(key?.Trim(), out var id) || id == Guid.Empty)
        {
            throw InvalidKey();
        }

        return id;
    }

    /// <summary>Parses and validates a branch setting provider key.</summary>
    public static (Guid CompanyId, Guid BranchId) ParseBranchKey(string? key)
    {
        var parts = key?.Trim().Split(':');
        if (parts is not { Length: 2 })
        {
            throw InvalidKey();
        }

        return (ParseCompanyKey(parts[0]), ParseCompanyKey(parts[1]));
    }

    /// <summary>Normalizes a company setting provider key.</summary>
    public static string NormalizeCompanyKey(string? key) => BuildCompanyKey(ParseCompanyKey(key));

    /// <summary>Normalizes a branch setting provider key.</summary>
    public static string NormalizeBranchKey(string? key)
    {
        var (company, branch) = ParseBranchKey(key);
        return BuildBranchKey(company, branch);
    }

    private static Guid Valid(Guid id) => id != Guid.Empty ? id : throw InvalidKey();

    private static RamshaErrorException InvalidKey() => new RamshaErrorException(RamshaResultStatus.Invalid)
        .WithLocalizedMessage<RamshaOrganizationResource>(OrganizationMessageKeys.InvalidSettingsProviderKey);
}
