using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public partial class OrganizationTests
{
    private static Mock<IRepository<T>> ManagementRepository<T>(List<T> rows) where T : class, IEntity
    {
        var repository = ReadRepository(rows);
        repository.Setup(x => x.FindAsync(It.IsAny<Expression<Func<T, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<T, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<T, bool>> predicate, IEnumerable<Expression<Func<T, object>>>? _, CancellationToken __)
                => Task.FromResult(rows.FirstOrDefault(predicate.Compile())));
        repository.Setup(x => x.GetListAsync(It.IsAny<Expression<Func<T, bool>>>(),
                It.IsAny<IEnumerable<Expression<Func<T, object>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Expression<Func<T, bool>> predicate, IEnumerable<Expression<Func<T, object>>>? _, CancellationToken __)
                => Task.FromResult(rows.Where(predicate.Compile()).ToList()));
        return repository;
    }

    private sealed class ManagementFixture : IDisposable
    {
        private readonly ServiceProvider provider;
        private readonly IServiceScope scope;
        public List<Company> Companies { get; } = [];
        public List<CompanyGroup> Groups { get; } = [];
        public List<Branch> Branches { get; } = [];
        public Mock<IPermissionRevisionInvalidator> Revisions { get; } = new();
        public Mock<IOrganizationManagementAuthorizer> Authorization { get; } = new();
        public OrganizationService Service { get; }
        public IUnitOfWorkManager Work { get; }
        public ManagementFixture()
        {
            provider = new ServiceCollection().AddScoped<Ramsha.UnitOfWork.UnitOfWork>()
                .AddSingleton<ICurrentUnitOfWork, Ramsha.UnitOfWork.CurrentUnitOfWork>()
                .AddScoped<IUnitOfWorkManager, Ramsha.UnitOfWork.UnitOfWorkManager>().BuildServiceProvider();
            scope = provider.CreateScope();
            Work = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            Authorization.Setup(x => x.AuthorizeAsync(It.IsAny<string>(), It.IsAny<Guid?>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
            Service = new OrganizationService(ManagementRepository(Companies).Object,
                ManagementRepository(Groups).Object, ManagementRepository(Branches).Object,
                Authorization.Object, Work, Revisions.Object);
        }
        public void Dispose() { scope.Dispose(); provider.Dispose(); }
    }

    private static readonly (string Permission, Func<IOrganizationService, Guid, Guid, Task> Call)[] NewManagementCalls =
    [
        (OrganizationPermissions.Companies.Update, (s, c, b) => s.UpdateCompanyAsync(c, new("code", "Name"))),
        (OrganizationPermissions.Companies.SetActive, (s, c, b) => s.SetCompanyActiveAsync(c, false)),
        (OrganizationPermissions.Companies.AssignGroup, (s, c, b) => s.RemoveGroupAsync(c)),
        (OrganizationPermissions.Companies.Default, (s, c, b) => s.GetBranchesAsync(c)),
        (OrganizationPermissions.Companies.Default, (s, c, b) => s.GetBranchAsync(c, b)),
        (OrganizationPermissions.Companies.UpdateBranch, (s, c, b) => s.UpdateBranchAsync(c, b, new("code", "Name", BranchType.Standard))),
        (OrganizationPermissions.Companies.SetBranchActive, (s, c, b) => s.SetBranchActiveAsync(c, b, false)),
        (OrganizationPermissions.CompanyGroups.Default, (s, c, b) => s.GetGroupAsync(c)),
        (OrganizationPermissions.CompanyGroups.Update, (s, c, b) => s.UpdateGroupAsync(c, new("code", "Name"))),
        (OrganizationPermissions.CompanyGroups.SetActive, (s, c, b) => s.SetGroupActiveAsync(c, false))
    ];

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)] [InlineData(9)]
    public async Task New_operations_authorize_exact_targets_before_repository_or_UoW_access(int operation)
    {
        var companyId = Guid.NewGuid(); var branchId = Guid.NewGuid();
        var (permission, call) = NewManagementCalls[operation];
        var authorization = new Mock<IOrganizationManagementAuthorizer>(MockBehavior.Strict);
        Guid? expectedCompany = operation < 7 ? companyId : null;
        Guid? expectedBranch = operation is 4 or 5 or 6 ? branchId : null;
        authorization.Setup(x => x.AuthorizeAsync(permission, expectedCompany, expectedBranch, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        var companies = new Mock<IRepository<Company>>(MockBehavior.Strict);
        var groups = new Mock<IRepository<CompanyGroup>>(MockBehavior.Strict);
        var branches = new Mock<IRepository<Branch>>(MockBehavior.Strict);
        var work = new Mock<IUnitOfWorkManager>(MockBehavior.Strict);
        var service = new OrganizationService(companies.Object, groups.Object, branches.Object,
            authorization.Object, work.Object, new NullPermissionRevisionInvalidator());
        await Assert.ThrowsAsync<RamshaErrorException>(() => call(service, companyId, branchId));
        authorization.Verify(x => x.AuthorizeAsync(permission, expectedCompany, expectedBranch, It.IsAny<CancellationToken>()), Times.Once);
        companies.VerifyNoOtherCalls(); groups.VerifyNoOtherCalls(); branches.VerifyNoOtherCalls(); work.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Company_and_group_updates_normalize_codes_keep_links_and_allow_unchanged_codes()
    {
        using var f = new ManagementFixture();
        var group = new CompanyGroup("group", "Group"); f.Groups.Add(group);
        var company = new Company("company", "Company", group.Id); f.Companies.Add(company);
        var updated = await f.Service.UpdateCompanyAsync(company.Id, new(" company ", " Updated Company "));
        Assert.Equal("COMPANY", updated.Code); Assert.Equal("Updated Company", updated.DisplayName);
        Assert.Equal(group.Id, updated.GroupId);
        var updatedGroup = await f.Service.UpdateGroupAsync(group.Id, new(" new-group ", " Updated Group "));
        Assert.Equal("NEW-GROUP", updatedGroup.Code); Assert.Equal("Updated Group", updatedGroup.DisplayName);
        Assert.Equal(updatedGroup, await f.Service.GetGroupAsync(group.Id));
        f.Revisions.Verify(x => x.BumpCompanyAsync(company.Id, CancellationToken.None), Times.Once);
        f.Revisions.Verify(x => x.BumpGlobalAsync(CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task Duplicate_normalized_codes_are_rejected_without_changing_existing_entities()
    {
        using var f = new ManagementFixture();
        var first = new Company("one", "One"); var second = new Company("two", "Two");
        f.Companies.AddRange([first, second]);
        var group = new CompanyGroup("one", "One"); f.Groups.AddRange([group, new("two", "Two")]);
        var companyError = await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.UpdateCompanyAsync(first.Id, new(" two ", "Changed")));
        var groupError = await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.UpdateGroupAsync(group.Id, new(" two ", "Changed")));
        Assert.Equal(RamshaResultStatus.Conflict, companyError.Status);
        Assert.Equal(RamshaResultStatus.Conflict, groupError.Status);
        Assert.Equal("ONE", first.Code); Assert.Equal("One", first.DisplayName);
        Assert.Equal("ONE", group.Code); Assert.Equal("One", group.DisplayName);
        f.Revisions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Branch_reads_and_writes_are_scoped_to_the_route_company_and_codes_are_unique_per_company()
    {
        using var f = new ManagementFixture();
        var company = new Company("a", "A"); var other = new Company("b", "B");
        f.Companies.AddRange([company, other]);
        var branch = new Branch(company.Id, "1", "First");
        var second = new Branch(company.Id, "2", "Second");
        var foreign = new Branch(other.Id, "3", "Foreign");
        f.Branches.AddRange([second, foreign, branch]);
        Assert.Equal(new[] { branch.Id, second.Id }, (await f.Service.GetBranchesAsync(company.Id)).Select(b => b.Id));
        Assert.Equal(branch.Id, (await f.Service.GetBranchAsync(company.Id, branch.Id)).Id);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.GetBranchAsync(company.Id, foreign.Id));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.UpdateBranchAsync(company.Id, foreign.Id, new("x", "X", BranchType.Sales)));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.SetBranchActiveAsync(company.Id, foreign.Id, false));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.UpdateBranchAsync(company.Id, branch.Id, new(" 2 ", "Changed", BranchType.Standard)));
        Assert.Equal("1", branch.Code);
        var updated = await f.Service.UpdateBranchAsync(company.Id, branch.Id, new(" 3 ", " Renamed ", BranchType.Sales));
        Assert.Equal("3", updated.Code); Assert.Equal("Renamed", updated.DisplayName);
        Assert.Equal(company.Id, updated.CompanyId); Assert.Equal(BranchType.Sales, updated.Type);
        Assert.False((await f.Service.SetBranchActiveAsync(company.Id, branch.Id, false)).IsActive);
        Assert.True((await f.Service.SetBranchActiveAsync(company.Id, branch.Id, true)).IsActive);
        Assert.True(foreign.IsActive);
    }

    [Fact]
    public async Task Main_branch_cannot_be_disabled_or_retyped_until_a_replacement_is_selected()
    {
        using var f = new ManagementFixture();
        var company = new Company("a", "A"); f.Companies.Add(company);
        var main = new Branch(company.Id, "main", "Main", isMain: true);
        var replacement = new Branch(company.Id, "next", "Next"); f.Branches.AddRange([main, replacement]);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.SetBranchActiveAsync(company.Id, main.Id, false));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Service.UpdateBranchAsync(company.Id, main.Id, new("new", "New", BranchType.Warehouse)));
        Assert.True(main.IsMain); Assert.True(main.IsActive); Assert.Equal("MAIN", main.Code);
        // The existing API can still select a replacement; the new operations then work.
        await f.Service.SetMainBranchAsync(company.Id, replacement.Id);
        Assert.False(main.IsMain); Assert.True(replacement.IsMain);
        await f.Service.UpdateBranchAsync(company.Id, main.Id, new("old", "Old", BranchType.Warehouse));
        await f.Service.SetBranchActiveAsync(company.Id, main.Id, false);
        Assert.False(main.IsActive); Assert.Equal(BranchType.Warehouse, main.Type);
    }

    [Fact]
    public async Task Status_changes_are_reversible_without_cascading_and_group_removal_is_idempotent()
    {
        using var f = new ManagementFixture();
        var group = new CompanyGroup("g", "Group"); f.Groups.Add(group);
        var company = new Company("c", "Company", group.Id); f.Companies.Add(company);
        var branch = new Branch(company.Id, "b", "Branch"); f.Branches.Add(branch);
        Assert.False((await f.Service.SetCompanyActiveAsync(company.Id, false)).IsActive);
        Assert.True(branch.IsActive); Assert.Equal(group.Id, company.GroupId);
        Assert.True((await f.Service.SetCompanyActiveAsync(company.Id, true)).IsActive);
        Assert.False((await f.Service.SetGroupActiveAsync(group.Id, false)).IsActive);
        Assert.True(company.IsActive); Assert.True(branch.IsActive);
        Assert.True((await f.Service.SetGroupActiveAsync(group.Id, true)).IsActive);
        await f.Service.RemoveGroupAsync(company.Id);
        await f.Service.RemoveGroupAsync(company.Id);
        Assert.Null(company.GroupId); Assert.Single(f.Groups);
    }

    [Fact]
    public async Task Revisions_for_new_mutations_wait_for_the_actual_ambient_commit()
    {
        using var f = new ManagementFixture();
        var company = new Company("a", "A"); f.Companies.Add(company);
        using var unit = f.Work.Begin(new UnitOfWorkOptions { IsTransactional = true });
        await f.Service.SetCompanyActiveAsync(company.Id, false);
        f.Revisions.VerifyNoOtherCalls();
        await unit.CompleteAsync();
        f.Revisions.Verify(x => x.BumpCompanyAsync(company.Id, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task Rolled_back_status_changes_do_not_publish_permission_revisions()
    {
        using var f = new ManagementFixture();
        var company = new Company("a", "A"); f.Companies.Add(company);
        using var unit = f.Work.Begin(new UnitOfWorkOptions { IsTransactional = true });
        await f.Service.SetCompanyActiveAsync(company.Id, false);
        await unit.RollbackAsync();
        await unit.CompleteAsync();
        f.Revisions.VerifyNoOtherCalls();
        // These repositories are in-memory doubles: DB state rollback is not asserted here.
    }

    [Fact]
    public async Task Every_new_operation_returns_not_found_for_missing_or_cross_company_targets()
    {
        using var f = new ManagementFixture();
        foreach (var (_, call) in NewManagementCalls)
        {
            var error = await Assert.ThrowsAsync<RamshaErrorException>(() => call(f.Service, Guid.NewGuid(), Guid.NewGuid()));
            Assert.Equal(RamshaResultStatus.NotFound, error.Status);
        }
    }

    [Fact]
    public void Entity_updates_validate_every_field_before_modifying_state_and_status_json_is_explicit()
    {
        var company = new Company("one", "One");
        var group = new CompanyGroup("one", "One");
        var branch = new Branch(company.Id, "one", "One");
        Assert.Throws<RamshaErrorException>(() => company.Update("changed", " "));
        Assert.Throws<RamshaErrorException>(() => group.Update("changed", " "));
        Assert.Throws<RamshaErrorException>(() => branch.Update("changed", "Changed", (BranchType)999));
        Assert.Equal("ONE", company.Code); Assert.Equal("ONE", group.Code); Assert.Equal("ONE", branch.Code);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SetOrganizationActiveInput>("{}"));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UpdateBranchInput>("{\"Code\":\"c\",\"DisplayName\":\"Name\"}"));
        Assert.False(JsonSerializer.Deserialize<SetOrganizationActiveInput>("{\"IsActive\":false}")!.IsActive);
    }
}
