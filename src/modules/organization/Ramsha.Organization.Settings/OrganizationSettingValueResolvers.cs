using Ramsha.Common.Domain;
using Ramsha.Organization.Shared;
using Ramsha.Settings;

namespace Ramsha.Organization.Settings;

/// <summary>
/// Runtime setting value resolver reading overrides for the active company.
/// </summary>
public sealed class CompanySettingValueResolver(ISettingStore store, ICurrentOrganization currentOrganization)
    : SettingValueResolver(OrganizationSettingProviderNames.Company), ISettingValueSource
{
    /// <inheritdoc />
    public Task<string?> GetSourceKeyAsync(SettingDefinition definition)
        => Task.FromResult<string?>(currentOrganization.CompanyId is { } company && company != Guid.Empty
            ? OrganizationSettingProviderKeys.BuildCompanyKey(company)
            : null);

    /// <inheritdoc />
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;

    /// <inheritdoc />
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
    {
        SettingValues.CheckType<T>(def);
        return currentOrganization.CompanyId is { } company && company != Guid.Empty
            ? store.TryGetValueAsync<T>(def, GetProviderName(), OrganizationSettingProviderKeys.BuildCompanyKey(company))
            : Task.FromResult(new SettingResolution<T>(false, default));
    }
}

/// <summary>
/// Runtime setting value resolver reading overrides for the active company branch.
/// </summary>
public sealed class BranchSettingValueResolver(ISettingStore store, ICurrentOrganization currentOrganization)
    : SettingValueResolver(OrganizationSettingProviderNames.Branch), ISettingValueSource
{
    /// <inheritdoc />
    public Task<string?> GetSourceKeyAsync(SettingDefinition definition)
        => Task.FromResult<string?>(currentOrganization.CompanyId is { } company && company != Guid.Empty &&
            currentOrganization.BranchId is { } branch && branch != Guid.Empty
            ? OrganizationSettingProviderKeys.BuildBranchKey(company, branch)
            : null);

    /// <inheritdoc />
    public override async Task<T?> ResolveAsync<T>(SettingDefinition def) where T : default
        => (await TryResolveAsync<T>(def)).Value;

    /// <inheritdoc />
    public override Task<SettingResolution<T>> TryResolveAsync<T>(SettingDefinition def) where T : default
    {
        SettingValues.CheckType<T>(def);
        return currentOrganization.CompanyId is { } company && company != Guid.Empty &&
            currentOrganization.BranchId is { } branch && branch != Guid.Empty
            ? store.TryGetValueAsync<T>(def, GetProviderName(), OrganizationSettingProviderKeys.BuildBranchKey(company, branch))
            : Task.FromResult(new SettingResolution<T>(false, default));
    }
}
