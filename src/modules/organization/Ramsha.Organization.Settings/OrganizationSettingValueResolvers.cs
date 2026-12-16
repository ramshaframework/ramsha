using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;
using Ramsha.Settings;

namespace Ramsha.Organization.Settings;

public sealed class CompanySettingValueResolver(ISettingStore store, ICurrentOrganization currentOrganization)
    : SettingValueResolver(OrganizationSettingProviderNames.Company)
{
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;

    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
    {
        SettingValues.CheckType<T>(def);
        return currentOrganization.CompanyId is { } company && company != Guid.Empty
            ? store.TryGetValueAsync<T>(def, GetProviderName(), OrganizationSettingProviderKeys.BuildCompanyKey(company))
            : Task.FromResult(new SettingResolution<T>(false, default));
    }
}

public sealed class BranchSettingValueResolver(ISettingStore store, ICurrentOrganization currentOrganization)
    : SettingValueResolver(OrganizationSettingProviderNames.Branch)
{
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;

    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
    {
        SettingValues.CheckType<T>(def);
        return currentOrganization.CompanyId is { } company && company != Guid.Empty &&
            currentOrganization.BranchId is { } branch && branch != Guid.Empty
            ? store.TryGetValueAsync<T>(def, GetProviderName(), OrganizationSettingProviderKeys.BuildBranchKey(company, branch))
            : Task.FromResult(new SettingResolution<T>(false, default));
    }
}
