using Ramsha.Settings;
using Ramsha.Organization.Shared;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Organization.Settings;

public sealed class CompanySettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(OrganizationSettingProviderNames.Company, store)
{
    public override Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(NormalizeProviderKey(providerKey));

    protected override string GetNormalizedProviderKey(string providerKey)
        => OrganizationSettingProviderKeys.NormalizeCompanyKey(providerKey);
}

public sealed class BranchSettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(OrganizationSettingProviderNames.Branch, store)
{
    public override Task<string?> GetSourceKeyAsync(SettingDefinition definition, string providerKey)
        => Task.FromResult<string?>(NormalizeProviderKey(providerKey));

    protected override string GetNormalizedProviderKey(string providerKey)
        => OrganizationSettingProviderKeys.NormalizeBranchKey(providerKey);
}
