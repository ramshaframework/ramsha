using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Settings;
using Ramsha.Security.Claims;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;

namespace Ramsha.Tests;

public sealed partial class SettingsTests
{
    [Fact]
    public async Task Organizational_effective_reads_follow_explicit_target_chain_and_replace_whole_JSON_objects()
    {
        var actor = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var current = new CurrentOrganization();
        var organization = EffectiveOrganization(actor, company, branch);
        using var database = new Database(configure: services => ConfigureEffectiveOrganization(services, current, organization.Object));
        database.SignIn(actor.ToString("D"), admin: true);
        var companyKey = company.ToString("D"); var branchKey = $"{company:D}:{branch:D}";
        var app = database.Services.GetRequiredService<ISettingsService>();
        await database.Manager.SetAsync<string>("Language", "{\"company\":true,\"mode\":\"light\"}", "Company", companyKey);
        await database.Manager.SetAsync<string>("Language", "{\"mode\":\"dark\"}", "U", actor.ToString("D"));
        using (current.Change(Guid.NewGuid(), Guid.NewGuid()))
        {
            var personal = await app.GetEffectiveAsync("Language", "U", null, new("Branch", branchKey));
            Assert.Equal("{\"mode\":\"dark\"}", personal.EffectiveValue); // No company field merge.
            var parent = await app.GetEffectiveAsync("Language", "Company", companyKey);
            Assert.Equal("{\"company\":true,\"mode\":\"light\"}", parent.EffectiveValue);
            Assert.Equal(new SettingEffectiveSourceDto("Company", companyKey), parent.Source);
            var inherited = await app.GetEffectiveAsync("Language", "Branch", branchKey);
            Assert.False(inherited.HasOverride); Assert.Equal(parent.EffectiveValue, inherited.EffectiveValue);
            Assert.Equal(parent.Source, inherited.Source);
            await database.Manager.SetAsync<string>("Language", "branch", "Branch", branchKey);
            inherited = await app.GetEffectiveAsync("Language", "Branch", branchKey);
            Assert.True(inherited.HasOverride); Assert.Equal("branch", inherited.OverrideValue);
            Assert.Equal(new SettingEffectiveSourceDto("Branch", branchKey), inherited.Source);
            await app.DeleteAsync("Language", "U", null);
            Assert.Equal("branch", (await app.GetEffectiveAsync("Language", "U", null, new("Branch", branchKey))).EffectiveValue);
            Assert.Equal(parent.EffectiveValue, (await app.GetEffectiveAsync("Language", "U", null, new("Company", companyKey))).EffectiveValue);
            Assert.Equal("ar", (await app.GetEffectiveAsync("Language", "U", null, new("G", ""))).EffectiveValue);
        }
        // Resolve the same chain through the trusted runtime API, including source keys.
        using (current.Change(company, branch))
        {
            var runtime = await database.Services.GetRequiredService<ISettingDetailedResolver>().ResolveDetailsAsync<string>("Language");
            Assert.Equal("branch", runtime.Value); Assert.Equal(new SettingValueSource("Branch", branchKey), runtime.Source);
        }
        await app.DeleteAsync("Language", "Branch", branchKey);
        await app.DeleteAsync("Language", "Company", companyKey);
        await database.Manager.SetAsync<string>("Language", "global", "G", "");
        Assert.Equal("global", (await app.GetEffectiveAsync("Language", "Branch", branchKey)).EffectiveValue);
    }

    [Fact]
    public async Task Personal_effective_context_requires_access_activity_and_correct_company_even_with_an_override()
    {
        var actor = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var organization = EffectiveOrganization(actor, company, branch);
        using var database = new Database(configure: services => ConfigureEffectiveOrganization(services, new CurrentOrganization(), organization.Object));
        database.SignIn(actor.ToString("D"), admin: true);
        var app = database.Services.GetRequiredService<ISettingsService>(); var key = $"{company:D}:{branch:D}";
        await database.Manager.SetAsync<string>("Language", "own", "U", actor.ToString("D"));
        await Error(400, () => app.GetEffectiveAsync("Language", "U", null));
        await Error(403, () => app.GetEffectiveAsync("Language", "U", Guid.NewGuid().ToString(), new("G", null)));
        organization.Setup(o => o.HasScopeAccessAsync(actor, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        await Error(403, () => app.GetEffectiveAsync("Language", "U", null, new("Branch", key)));
        organization.Setup(o => o.HasScopeAccessAsync(actor, company, branch, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        organization.Setup(o => o.GetBranchAsync(company, branch, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrganizationScopeBranchInfo(branch, company, "B", "Branch", false));
        await Error(403, () => app.GetEffectiveAsync("Language", "U", null, new("Branch", key)));
        organization.Setup(o => o.GetBranchAsync(company, branch, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrganizationScopeBranchInfo(branch, Guid.NewGuid(), "B", "Branch", true));
        await Error(403, () => app.GetEffectiveAsync("Language", "U", null, new("Branch", key)));
        await Error(403, () => app.GetEffectiveAsync("Language", "Branch", key));
        organization.Setup(o => o.GetCompanyAsync(company, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrganizationScopeCompanyInfo(company, "C", "Company", false));
        await Error(403, () => app.GetEffectiveAsync("Language", "U", null, new("Company", company.ToString())));
        await Error(403, () => app.GetEffectiveAsync("Language", "Company", company.ToString()));
    }

    [Theory]
    [InlineData("G")]
    [InlineData("Company")]
    [InlineData("Branch")]
    [InlineData("U")]
    public async Task Composite_value_validation_cannot_be_bypassed_by_target_level(string provider)
    {
        var actor = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var organization = EffectiveOrganization(actor, company, branch);
        var validator = new Mock<ISettingValueValidator>();
        validator.Setup(v => v.ValidateAsync(It.Is<SettingDefinition>(d => d.Name == "Language"), It.IsAny<object>(),
            It.IsAny<string>(), It.IsAny<string>())).ThrowsAsync(new RamshaErrorException((RamshaResultStatus)400));
        using var database = new Database(configure: services =>
        {
            ConfigureEffectiveOrganization(services, new CurrentOrganization(), organization.Object);
            services.AddSingleton(validator.Object);
        });
        database.SignIn(actor.ToString("D"), admin: true);
        var key = provider switch { "G" => "", "U" => actor.ToString("D"), "Company" => company.ToString("D"), _ => $"{company:D}:{branch:D}" };
        var app = database.Services.GetRequiredService<ISettingsService>();
        await Error(400, () => app.SetAsync("Language", Value("\"invalid-json\"", provider, key)));
        await Error(400, () => database.Manager.SetAsync<string>("Language", "invalid-json", provider, key));
        await Error(400, () => database.Store.SetAsync<string>(database.Definitions[0], "invalid-json", provider, key));
        Assert.False((await app.GetEffectiveAsync("Language", provider, key, provider == "U" ? new("G", "") : null)).HasOverride);
    }

    private static Mock<IOrganizationScopeAccessValidator> EffectiveOrganization(Guid actor, Guid company, Guid branch)
    {
        var organization = new Mock<IOrganizationScopeAccessValidator>();
        organization.Setup(o => o.GetCompanyAsync(company, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrganizationScopeCompanyInfo(company, "C", "Company", true));
        organization.Setup(o => o.GetBranchAsync(company, branch, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new OrganizationScopeBranchInfo(branch, company, "B", "Branch", true));
        organization.Setup(o => o.HasScopeAccessAsync(actor, company, It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        organization.Setup(o => o.HasAllBranchesAccessAsync(actor, company, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        return organization;
    }

    private static void ConfigureEffectiveOrganization(IServiceCollection services, ICurrentOrganization current,
        IOrganizationScopeAccessValidator organizations)
    {
        var grants = new Mock<IPermissionStore>();
        grants.Setup(g => g.IsAssignedAsync(It.IsAny<string>(), "U", It.IsAny<string>())).ReturnsAsync(true);
        var permissions = new Mock<IPermissionChecker>();
        permissions.Setup(p => p.IsAssignedAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<string>())).ReturnsAsync(true);
        services.AddSingleton(current).AddSingleton(organizations).AddSingleton(grants.Object).AddSingleton(permissions.Object);
        services.AddTransient<ISettingManagementAuthorizer, SettingManagementAuthorizer>();
        services.AddOrganizationSettingsServices();
    }
}
