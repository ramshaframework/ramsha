using Ramsha.Organization.Shared;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Organization.Settings;

/// <summary>
/// Setting management resolver for the <c>Company</c> provider scope.
/// </summary>
public sealed class CompanySettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(OrganizationSettingProviderNames.Company, store)
{
    /// <inheritdoc />
    public override Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(NormalizeProviderKey(providerKey));

    /// <inheritdoc />
    protected override string GetNormalizedProviderKey(string providerKey)
        => OrganizationSettingProviderKeys.NormalizeCompanyKey(providerKey);
}

/// <summary>
/// Setting management resolver for the <c>Branch</c> provider scope.
/// </summary>
public sealed class BranchSettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(OrganizationSettingProviderNames.Branch, store)
{
    /// <inheritdoc />
    public override Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(NormalizeProviderKey(providerKey));

    /// <inheritdoc />
    protected override string GetNormalizedProviderKey(string providerKey)
        => OrganizationSettingProviderKeys.NormalizeBranchKey(providerKey);
}
