using Ramsha.Organization.Shared;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Organization.Settings;

public sealed class CompanySettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(OrganizationSettingProviderNames.Company, store)
{
    protected override string GetNormalizedProviderKey(string providerKey)
        => OrganizationSettingProviderKeys.NormalizeCompanyKey(providerKey);
}

public sealed class BranchSettingManagerResolver(ISettingManagerStore store)
    : SettingManagerResolver(OrganizationSettingProviderNames.Branch, store)
{
    protected override string GetNormalizedProviderKey(string providerKey)
        => OrganizationSettingProviderKeys.NormalizeBranchKey(providerKey);
}
