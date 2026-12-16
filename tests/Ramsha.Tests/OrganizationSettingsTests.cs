using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Authorization;
using Ramsha.Common.Domain;
using Ramsha.Organization.Settings;
using Ramsha.Organization.Shared;
using Ramsha.Security.Claims;
using Ramsha.Settings;
using Ramsha.SettingsManagement.Application;
using Ramsha.SettingsManagement.Contracts;
using Ramsha.SettingsManagement.Domain;
using Ramsha.SettingsManagement.Shared;

namespace Ramsha.Tests;

public class OrganizationSettingsTests
{
    [Fact]
    public void Keys_are_canonical_and_branch_identity_includes_company()
    {
        var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        Assert.Equal(company.ToString("D"), OrganizationSettingProviderKeys.NormalizeCompanyKey(company.ToString("B").ToUpperInvariant()));
        Assert.Equal($"{company:D}:{branch:D}", OrganizationSettingProviderKeys.NormalizeBranchKey($" {company:B}:{branch:N} "));
        Assert.NotEqual(OrganizationSettingProviderKeys.BuildBranchKey(company, branch), OrganizationSettingProviderKeys.BuildBranchKey(Guid.NewGuid(), branch));
        foreach (var key in new[] { "", "broken", Guid.Empty.ToString(), "a:b:c" })
            Assert.Throws<RamshaErrorException>(() => OrganizationSettingProviderKeys.ParseCompanyKey(key));
        foreach (var key in new[] { "", company.ToString(), $"{company}:{Guid.Empty}", $"{company}:{branch}:extra" })
            Assert.Throws<RamshaErrorException>(() => OrganizationSettingProviderKeys.ParseBranchKey(key));
        Assert.Equal("Company", OrganizationSettingProviderNames.Company);
        Assert.NotEqual("C", OrganizationSettingProviderNames.Company);
    }

    [Fact]
    public async Task Runtime_reads_exact_scope_and_does_not_treat_false_zero_or_empty_as_absent()
    {
        var company = Guid.NewGuid(); var branch = Guid.NewGuid(); var current = new CurrentOrganization();
        var store = new Mock<ISettingStore>(MockBehavior.Strict);
        var flag = SettingDefinition.Create("Flag", true);
        var number = SettingDefinition.Create("Number", 12);
        var text = SettingDefinition.Create("Text", "default");
        var key = OrganizationSettingProviderKeys.BuildBranchKey(company, branch);
        store.Setup(x => x.TryGetValueAsync<bool>(flag, "Branch", key)).ReturnsAsync(new SettingResolution<bool>(true, false));
        store.Setup(x => x.TryGetValueAsync<int>(number, "Branch", key)).ReturnsAsync(new SettingResolution<int>(true, 0));
        store.Setup(x => x.TryGetValueAsync<string>(text, "Branch", key)).ReturnsAsync(new SettingResolution<string>(true, ""));
        var resolver = new BranchSettingValueResolver(store.Object, current);
        Assert.False((await resolver.TryResolveAsync<bool>(flag)).Found);
        using (current.Change(company)) Assert.False((await resolver.TryResolveAsync<bool>(flag)).Found);
        using (current.Change(company, branch))
        {
            var value = await resolver.TryResolveAsync<bool>(flag); Assert.True(value.Found); Assert.False(value.Value);
            Assert.Equal(0, await resolver.ResolveAsync<int>(number));
            Assert.Equal("", await resolver.ResolveAsync<string>(text));
            Assert.Throws<RamshaErrorException>(() => { _ = resolver.TryResolveAsync<int>(flag); });
        }
        store.VerifyAll();
    }

    [Fact]
    public async Task Missing_branch_override_falls_through_to_company_and_provider_filters_are_respected()
    {
        var company = Guid.NewGuid(); var branch = Guid.NewGuid(); var current = new CurrentOrganization();
        var definition = SettingDefinition.Create("Size", 10); definition.Providers = ["Branch", "Company"];
        var definitions = new Mock<ISettingDefinitionStore>(); definitions.Setup(x => x.FindAsync("Size")).ReturnsAsync(definition);
        var store = new Mock<ISettingStore>();
        store.Setup(x => x.TryGetValueAsync<int>(definition, "Company", company.ToString("D"))).ReturnsAsync(new SettingResolution<int>(true, 42));
        var values = new Mock<ISettingValueResolverManager>();
        values.SetupGet(x => x.Resolvers).Returns([new BranchSettingValueResolver(store.Object, current), new CompanySettingValueResolver(store.Object, current)]);
        var resolver = new SettingResolver(definitions.Object, values.Object);
        using (current.Change(company, branch)) Assert.Equal(42, await resolver.ResolveAsync<int>("Size"));
        definition.Providers = ["Branch"];
        using (current.Change(company, branch)) Assert.Equal(0, await resolver.ResolveAsync<int>("Size"));
        Assert.Null(current.CompanyId);
    }

    [Fact]
    public void Registration_is_idempotent_and_orders_providers_without_type_name_matching()
    {
        var services = new ServiceCollection(); services.AddOptions();
        services.AddTransient<ISettingManagementAuthorizer, SettingManagementAuthorizer>();
        services.AddOrganizationSettingsServices(); services.AddOrganizationSettingsServices();
        // Deliberately register normal defaults AFTER the bridge.
        services.Configure<RamshaSettingsOptions>(o =>
        {
            o.ValueResolvers.Add<UserSettingValueResolver>(); o.ValueResolvers.Add<GlobalSettingValueResolver>();
            o.ValueResolvers.Add<ConfigurationSettingValueResolver>(); o.ValueResolvers.Add<MemorySettingValueResolver>();
        });
        services.Configure<SettingsManagementOptions>(o =>
        { o.ManagerResolvers.Add<UserSettingManagerResolver>(); o.ManagerResolvers.Add<GlobalSettingManagerResolver>(); });
        using var root = services.BuildServiceProvider();
        Assert.Equal(new[] { typeof(UserSettingValueResolver), typeof(BranchSettingValueResolver), typeof(CompanySettingValueResolver),
            typeof(GlobalSettingValueResolver), typeof(ConfigurationSettingValueResolver), typeof(MemorySettingValueResolver) },
            root.GetRequiredService<IOptions<RamshaSettingsOptions>>().Value.ValueResolvers);
        Assert.Equal(new[] { typeof(UserSettingManagerResolver), typeof(BranchSettingManagerResolver), typeof(CompanySettingManagerResolver), typeof(GlobalSettingManagerResolver) },
            root.GetRequiredService<IOptions<SettingsManagementOptions>>().Value.ManagerResolvers);
        Assert.Single(services.Where(x => x.ServiceType == typeof(ISettingManagementAuthorizer) && !x.IsKeyedService));
    }

    [Fact]
    public async Task Management_resolvers_normalize_explicit_target_not_ambient_selection()
    {
        var company = Guid.NewGuid(); var branch = Guid.NewGuid(); var store = new Mock<ISettingManagerStore>();
        var companyResolver = new CompanySettingManagerResolver(store.Object); var branchResolver = new BranchSettingManagerResolver(store.Object);
        Assert.Equal(company.ToString("D"), companyResolver.NormalizeProviderKey(company.ToString("B")));
        Assert.Equal($"{company:D}:{branch:D}", branchResolver.NormalizeProviderKey($"{company:N}:{branch:N}"));
        var definition = SettingDefinition.Create("Flag", true);
        await branchResolver.SetAsync(definition, false, $"{company:N}:{branch:N}");
        store.Verify(x => x.SetAsync(definition, false, "Branch", $"{company:D}:{branch:D}", true), Times.Once);
        Assert.Throws<RamshaErrorException>(() => branchResolver.NormalizeProviderKey(branch.ToString()));
    }

    [Fact]
    public async Task Authorizer_uses_actual_target_and_operation_and_restores_ambient_scope()
    {
        var f = new AccessFixture(); var ambient = Guid.NewGuid();
        f.Permissions.Setup(x => x.IsAssignedAsync(f.Actor, SettingsManagementPermissions.Update))
            .ReturnsAsync(() => f.Current.CompanyId == f.Company && f.Current.BranchId == f.Branch);
        using (f.Current.Change(ambient))
        {
            Assert.True((await f.Authorizer.AuthorizeAsync(f.BranchResource(SettingManagementOperation.Write))).IsPrivileged);
            var error = await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(f.BranchResource(SettingManagementOperation.Reset)));
            Assert.Equal(RamshaResultStatus.Forbidden, error.Status);
            Assert.Equal(ambient, f.Current.CompanyId); Assert.Null(f.Current.BranchId);
        }
    }

    [Fact]
    public async Task Company_scope_requires_organization_access_and_global_permission_does_not_create_membership()
    {
        var f = new AccessFixture(); f.Global = true;
        f.AllBranches = false; f.CompanyAccess = false;
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(new(SettingManagementOperation.Write, "Company", f.Company.ToString())));
        Assert.True((await f.Authorizer.AuthorizeAsync(f.BranchResource(SettingManagementOperation.Write))).IsPrivileged);
        f.BranchAccess = false;
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(f.BranchResource(SettingManagementOperation.Write)));
    }

    [Fact]
    public async Task Inactive_and_wrong_company_branches_are_rejected_even_for_global_manager()
    {
        var f = new AccessFixture(); f.Global = true; f.BranchActive = false;
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(f.BranchResource(SettingManagementOperation.Write)));
        f.BranchActive = true; f.BranchCompany = Guid.NewGuid();
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(f.BranchResource(SettingManagementOperation.Write)));
    }

    [Fact]
    public async Task Global_target_needs_exact_global_U_permission_and_personal_targets_never_elevate()
    {
        var f = new AccessFixture();
        f.Permissions.Setup(x => x.IsAssignedAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<string>())).ReturnsAsync(true);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(new(SettingManagementOperation.Write, "G", "")));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(new(SettingManagementOperation.Write, "U", Guid.NewGuid().ToString())));
        f.Global = true;
        Assert.True((await f.Authorizer.AuthorizeAsync(new(SettingManagementOperation.Write, "G", ""))).IsPrivileged);
        var own = new SettingManagementResource(SettingManagementOperation.Write, "U", f.User.ToString(), "Flag", IsUserEditable: true);
        f.Fallback.Setup(x => x.AuthorizeAsync(own)).ReturnsAsync(new SettingManagementAccess(false));
        Assert.False((await f.Authorizer.AuthorizeAsync(own)).IsPrivileged);
        f.Fallback.Verify(x => x.AuthorizeAsync(own), Times.Never);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(new(
            SettingManagementOperation.Write, "U", Guid.NewGuid().ToString())));
    }

    [Theory]
    [InlineData(SettingManagementOperation.Read)]
    [InlineData(SettingManagementOperation.Write)]
    [InlineData(SettingManagementOperation.Reset)]
    public async Task Personal_items_remain_self_only_non_secret_and_user_editable_even_for_global_managers(SettingManagementOperation operation)
    {
        var f = new AccessFixture(); f.Global = true;
        f.Permissions.Setup(x => x.IsAssignedAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<string>())).ReturnsAsync(true);
        var personal = new SettingManagementResource(operation, "U", f.User.ToString("D"), "Personal", IsUserEditable: true);
        Assert.False((await f.Authorizer.AuthorizeAsync(personal)).IsPrivileged);
        Assert.False((await f.Authorizer.AuthorizeAsync(personal with { ProviderKey = " " + f.User.ToString("B") + " " })).IsPrivileged);
        Assert.False((await f.Authorizer.AuthorizeAsync(personal with { ProviderKey = null })).IsPrivileged);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(personal with { IsSecret = true }));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(personal with { IsUserEditable = false }));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(personal with { ProviderKey = Guid.NewGuid().ToString() }));
        Assert.False((await f.Authorizer.AuthorizeAsync(new(SettingManagementOperation.DiscoverProvider, "U", null))).IsPrivileged);
    }

    [Fact]
    public async Task Custom_host_can_narrow_personal_access_but_cannot_upgrade_it()
    {
        var f = new AccessFixture();
        var decorated = new OrganizationSettingManagementAuthorizer(f.Access, f.Current, f.Fallback.Object, false);
        var own = new SettingManagementResource(SettingManagementOperation.Read, "U", f.User.ToString(), "Personal", IsUserEditable: true);
        f.Fallback.Setup(x => x.AuthorizeAsync(own)).ReturnsAsync(new SettingManagementAccess(true));
        Assert.False((await decorated.AuthorizeAsync(own)).IsPrivileged);
        f.Fallback.Setup(x => x.AuthorizeAsync(own)).ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        await Assert.ThrowsAsync<RamshaErrorException>(() => decorated.AuthorizeAsync(own));
        f.Fallback.Verify(x => x.AuthorizeAsync(own), Times.Exactly(2));
    }

    [Fact]
    public async Task Explicit_host_authorizer_still_controls_items_and_target_discovery()
    {
        var f = new AccessFixture(); f.Global = true;
        f.Fallback.Setup(x => x.AuthorizeAsync(It.IsAny<SettingManagementResource>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        var decorated = new OrganizationSettingManagementAuthorizer(f.Access, f.Current, f.Fallback.Object, false);
        await Assert.ThrowsAsync<RamshaErrorException>(() => decorated.AuthorizeAsync(f.BranchResource(SettingManagementOperation.Read)));
        var provider = new BranchSettingTargetProvider(f.Access, f.Organization.Object, decorated);
        Assert.Empty(await provider.GetTargetsAsync(new()));
    }

    [Fact]
    public async Task Target_discovery_builds_keys_filters_search_and_supports_branch_only_managers()
    {
        var f = new AccessFixture(); f.AllBranches = false;
        f.Permissions.Setup(x => x.IsAssignedAsync(f.Actor, SettingsManagementPermissions.Default))
            .ReturnsAsync(() => f.Current.CompanyId == f.Company && f.Current.BranchId == f.Branch);
        var companies = new CompanySettingTargetProvider(f.Access, f.Organization.Object, f.Authorizer);
        Assert.Empty(await companies.GetTargetsAsync(new()));
        var branches = new BranchSettingTargetProvider(f.Access, f.Organization.Object, f.Authorizer);
        var target = Assert.Single(await branches.GetTargetsAsync(new(Search: "branch")));
        Assert.Equal($"{f.Company:D}:{f.Branch:D}", target.ProviderKey); Assert.Equal(f.Company, target.CompanyId);
        Assert.Empty(await branches.GetTargetsAsync(new(Search: "not-present")));
        Assert.Empty(await branches.GetTargetsAsync(new(ParentProviderKey: Guid.NewGuid().ToString())));
        Assert.True((await f.Authorizer.AuthorizeAsync(new(SettingManagementOperation.DiscoverProvider, "Branch", null))).IsPrivileged);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Authorizer.AuthorizeAsync(new(SettingManagementOperation.DiscoverProvider, "Company", null)));
    }

    [Fact]
    public async Task Target_service_is_usable_without_organization_and_rejects_anonymous_calls()
    {
        var f = new AccessFixture(); var service = new SettingManagementTargetService(f.Principal.Object, []);
        Assert.Empty(await service.GetTargetsAsync("Company", new()));
        f.Principal.SetupGet(x => x.Principal).Returns(new ClaimsPrincipal(new ClaimsIdentity()));
        var error = await Assert.ThrowsAsync<RamshaErrorException>(() => service.GetTargetsAsync("Company", new()));
        Assert.Equal(RamshaResultStatus.Unauthenticated, error.Status);
    }

    [Fact]
    public async Task Optional_permission_extension_keeps_legacy_names_and_adds_scoped_providers()
    {
        var services = new ServiceCollection();
        services.AddTransient<SettingsManagementPermissionDefinitionProvider>();
        services.AddTransient<OrganizationSettingsPermissionDefinitionProvider>();
        using var root = services.BuildServiceProvider();
        var options = new RamshaPermissionOptions();
        options.DefinitionProviders.Add<OrganizationSettingsPermissionDefinitionProvider>();
        options.DefinitionProviders.Add<SettingsManagementPermissionDefinitionProvider>();
        var store = new InMemoryPermissionDefinitionStore(root, Options.Create(options));
        foreach (var name in new[] { SettingsManagementPermissions.Default, SettingsManagementPermissions.Update, SettingsManagementPermissions.Reset })
            Assert.Equal(new[] { "U", "R", "RC", "RCB", "UC", "UCB" }, (await store.GetPermissionAsync(name))!.Providers);
        Assert.Equal(new[] { "U" }, (await store.GetPermissionAsync(SettingsManagementPermissions.ManageGlobal))!.Providers);
        Assert.DoesNotContain(typeof(SettingResolver).Assembly.GetReferencedAssemblies(), x => x.Name!.StartsWith("Ramsha.Organization"));
        Assert.DoesNotContain(typeof(SettingManagementTargetService).Assembly.GetReferencedAssemblies(), x => x.Name!.StartsWith("Ramsha.Organization"));
        Assert.Equal("Ramsha.Organization.Permissions", typeof(Ramsha.Organization.Permissions.OrganizationPermissionsModule).Assembly.GetName().Name);
    }

    [Fact]
    public async Task Http_target_action_delegates_explicit_parent_and_cancellation_without_organization_dependency()
    {
        var targets = new Mock<ISettingManagementTargetService>();
        var company = Guid.NewGuid().ToString();
        using var cancel = new CancellationTokenSource();
        var expected = new[] { new SettingTargetOptionDto("opaque-key", "Branch") };
        targets.Setup(x => x.GetTargetsAsync("Branch", new SettingManagementTargetQuery("search", company, SettingManagementOperation.Write), cancel.Token))
            .ReturnsAsync(expected);
        var controller = new Ramsha.SettingsManagement.Api.SettingsController(Mock.Of<ISettingsService>());
        Assert.Same(expected, await controller.GetTargetsAsync(targets.Object, "Branch", "search", company, SettingManagementOperation.Write, cancel.Token));
        targets.VerifyAll();
        Assert.DoesNotContain(controller.GetType().Assembly.GetReferencedAssemblies(), x => x.Name!.StartsWith("Ramsha.Organization"));
    }

    private sealed class AccessFixture
    {
        public Guid User { get; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        public Guid Branch { get; } = Guid.NewGuid();
        public bool Global, AllBranches = true, CompanyAccess = true, BranchAccess = true, BranchActive = true;
        public Guid BranchCompany;
        public ClaimsPrincipal Actor { get; }
        public CurrentOrganization Current { get; } = new();
        public Mock<IPrincipalAccessor> Principal { get; } = new();
        public Mock<IOrganizationScopeAccessValidator> Organization { get; } = new();
        public Mock<IPermissionChecker> Permissions { get; } = new();
        public Mock<IPermissionStore> Grants { get; } = new();
        public Mock<ISettingManagementAuthorizer> Fallback { get; } = new();
        public OrganizationSettingsAccess Access { get; }
        public OrganizationSettingManagementAuthorizer Authorizer { get; }
        public AccessFixture()
        {
            BranchCompany = Company;
            Actor = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, User.ToString())], "test"));
            Principal.SetupGet(x => x.Principal).Returns(Actor);
            Organization.Setup(x => x.GetCompanyAsync(Company, It.IsAny<CancellationToken>())).ReturnsAsync(new OrganizationScopeCompanyInfo(Company, "C1", "Company", true));
            Organization.Setup(x => x.GetBranchAsync(Company, Branch, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new OrganizationScopeBranchInfo(Branch, BranchCompany, "B1", "Branch", BranchActive));
            Organization.Setup(x => x.HasAllBranchesAccessAsync(User, Company, It.IsAny<CancellationToken>())).ReturnsAsync(() => AllBranches);
            Organization.Setup(x => x.HasScopeAccessAsync(User, Company, Branch, It.IsAny<CancellationToken>())).ReturnsAsync(() => BranchAccess);
            Organization.Setup(x => x.HasScopeAccessAsync(User, Company, null, It.IsAny<CancellationToken>())).ReturnsAsync(() => CompanyAccess);
            Organization.Setup(x => x.GetAccessibleCompaniesAsync(User, It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyList<OrganizationScopeCompanyInfo>)[new(Company, "C1", "Company", true)]);
            Organization.Setup(x => x.GetAccessibleBranchesAsync(User, Company, It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyList<OrganizationScopeBranchInfo>)[new(Branch, Company, "B1", "Branch", true)]);
            Fallback.Setup(x => x.AuthorizeAsync(It.IsAny<SettingManagementResource>())).ReturnsAsync(new SettingManagementAccess(true));
            Grants.Setup(x => x.IsAssignedAsync(SettingsManagementPermissions.ManageGlobal, "U", User.ToString("D"))).ReturnsAsync(() => Global);
            Access = new(Principal.Object, Permissions.Object, Grants.Object, Organization.Object, Current);
            Authorizer = new(Access, Current, Fallback.Object, true);
        }
        public SettingManagementResource BranchResource(SettingManagementOperation operation)
            => new(operation, "Branch", OrganizationSettingProviderKeys.BuildBranchKey(Company, Branch));
    }
}
