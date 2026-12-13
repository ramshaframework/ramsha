using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Shared;

namespace Ramsha.Tests;

public partial class OrganizationTests
{
    private static void SetupHubDirectory(MembershipDatabase f)
    {
        f.UserFinder.Setup(x => x.QueryAsync(It.IsAny<string?>(), It.IsAny<IReadOnlyCollection<Guid>?>(),
            It.IsAny<IReadOnlyCollection<Guid>?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string? search, IReadOnlyCollection<Guid>? include, IReadOnlyCollection<Guid>? exclude, int page, int size, CancellationToken _) =>
            {
                page = Math.Clamp(page, 1, int.MaxValue / 100); size = Math.Clamp(size, 1, 100);
                var users = f.Users.Values.Where(x => (include is null || include.Contains(x.Id)) &&
                    (exclude is null || !exclude.Contains(x.Id)) && (search is null || x.UserName!.Contains(search, StringComparison.OrdinalIgnoreCase)))
                    .OrderBy(x => x.UserName).ThenBy(x => x.Id).ToArray();
                return new PagedResultDto<UserInfo<Guid>>(users.Length, page, size, users.Skip((page - 1) * size).Take(size).ToArray());
            });
    }

    [Fact]
    public async Task Access_detail_database_query_count_does_not_grow_per_company()
    {
        var counter = new DirectoryQueryCounter();
        await using var f = new MembershipDatabase(interceptor: counter); await f.Initialize();
        var user = f.AddUser(); var role = f.AddRole();
        async Task SeedCompany(int n)
        {
            var company = new Company($"c{n}", $"Company {n}"); var branch = new Branch(company.Id, "one", "One");
            await f.InDatabase(db =>
            {
                db.AddRange(company, branch, new UserCompanyAccess(user, company.Id, BranchAccessMode.SelectedBranches),
                    new UserBranchAccess(user, company.Id, branch.Id), new RoleCompanyAssignment(user, role, company.Id),
                    new RoleBranchAssignment(user, role, company.Id, branch.Id));
                return Task.CompletedTask;
            });
        }
        await SeedCompany(0);
        var service = f.Services.GetRequiredService<IOrganizationAccessService>();
        counter.Commands.Clear(); await service.GetUserAsync(user);
        var baseline = counter.Commands.Count;
        for (var i = 1; i <= 8; i++) await SeedCompany(i);
        counter.Commands.Clear(); var detail = await service.GetUserAsync(user);
        Assert.Equal(9, detail.Companies.Count); Assert.Equal(18, detail.ScopedRoles.Count);
        Assert.Equal(baseline, counter.Commands.Count); Assert.InRange(baseline, 1, 10);
    }

    [Fact]
    public async Task Access_hub_includes_global_only_users_all_retained_roles_and_explicit_memberships_with_stable_versions()
    {
        await using var f = new MembershipDatabase(); await f.Initialize(); SetupHubDirectory(f);
        var user = f.AddUser("Reader"); var globalUser = f.AddUser("Global"); f.AddUser("NoAccess");
        var role = f.AddRole("Accountant");
        var a = new Company("a", "Company A"); var b = new Company("b", "Company B"); b.SetActive(false);
        var branch = new Branch(a.Id, "one", "Branch One"); branch.SetActive(false);
        var companyRole = new RoleCompanyAssignment(user, role, a.Id);
        var expired = new RoleBranchAssignment(user, role, a.Id, branch.Id, DateTimeOffset.UtcNow.AddDays(-1));
        var retained = new RoleCompanyAssignment(user, role, b.Id); retained.Update(false, null);
        await f.InDatabase(db =>
        {
            db.AddRange(a, b, branch, new GlobalOrganizationAccess(globalUser),
                new UserCompanyAccess(user, a.Id, BranchAccessMode.SelectedBranches),
                new UserBranchAccess(user, a.Id, branch.Id), companyRole, expired, retained);
            return Task.CompletedTask;
        });
        var service = f.Services.GetRequiredService<IOrganizationAccessService>();
        var all = await service.GetUsersAsync(new(PageSize: 1000));
        Assert.Equal(3, all.TotalCount); Assert.Equal(100, all.PageSize);
        var summary = Assert.Single(all.Items, x => x.UserId == user);
        Assert.Equal(1, summary.CompanyCount); Assert.Equal(1, summary.ActiveScopedRoleCount);
        Assert.Equal(0, Assert.Single(all.Items, x => x.UserId == globalUser).CompanyCount);
        var detail = await service.GetUserAsync(user);
        Assert.Equal(summary.AccessVersion, detail.AccessVersion);
        Assert.Equal(detail.AccessVersion, (await service.GetUserAsync(user)).AccessVersion);
        var member = Assert.Single(detail.Companies);
        Assert.Equal("A", member.CompanyCode); Assert.False(Assert.Single(member.Branches).IsActive);
        Assert.Equal(3, detail.ScopedRoles.Count);
        Assert.Contains(detail.ScopedRoles, x => x.CompanyId == b.Id && x.CompanyDisplayName == "Company B" && !x.IsActive);
        Assert.Contains(detail.ScopedRoles, x => x.BranchId == branch.Id && x.BranchCode == "ONE" && x.RoleName == "Accountant");
        var globalOnly = await service.GetUsersAsync(new(HasGlobalAccess: true));
        Assert.Equal(globalUser, Assert.Single(globalOnly.Items).UserId);
        Assert.Empty((await service.GetUsersAsync(new(HasGlobalAccess: true, CompanyId: a.Id))).Items);
        Assert.Equal(user, Assert.Single((await service.GetUsersAsync(new(CompanyId: a.Id, HasGlobalAccess: false))).Items).UserId);
        Assert.Equal(user, Assert.Single((await service.GetUsersAsync(new(Search: "read"))).Items).UserId);
        await f.InDatabase(db => { db.Add(new GlobalOrganizationAccess(user)); return Task.CompletedTask; });
        Assert.NotEqual(detail.AccessVersion, (await service.GetUserAsync(user)).AccessVersion);
        var missing = await Assert.ThrowsAsync<RamshaErrorException>(() => service.GetUserAsync(Guid.NewGuid()));
        Assert.Equal(404, (int)missing.Status);
    }

    [Fact]
    public async Task Access_hub_pages_users_without_per_user_lookups_and_authorizes_before_directory_reads()
    {
        await using var f = new MembershipDatabase(); await f.Initialize(); SetupHubDirectory(f);
        for (var i = 0; i < 12; i++) f.AddUser($"User{i:D2}");
        var service = f.Services.GetRequiredService<IOrganizationAccessService>();
        var first = await service.GetUsersAsync(new(PageSize: 3));
        var second = await service.GetUsersAsync(new(PageNumber: 2, PageSize: 3));
        Assert.Equal(12, first.TotalCount); Assert.Equal(3, second.Items.Count);
        Assert.Empty(first.Items.Select(x => x.UserId).Intersect(second.Items.Select(x => x.UserId)));
        f.UserFinder.Verify(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        f.Authorizer.Setup(x => x.AuthorizeAsync(OrganizationPermissions.Access.Default, null, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException((RamshaResultStatus)403));
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.GetUsersAsync(new()));
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.GetUserAsync(Guid.NewGuid()));
        f.UserFinder.Verify(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Assignment_query_filters_and_pages_both_tables_without_changing_legacy_exact_scope_list()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var user = f.AddUser("Assignee"); var otherUser = f.AddUser("Other"); var role = f.AddRole("Reader"); var otherRole = f.AddRole("OtherRole");
        var a = new Company("a", "A"); var b = new Company("b", "B");
        var branch = new Branch(a.Id, "one", "One");
        var inactive = new RoleBranchAssignment(user, otherRole, a.Id, branch.Id); inactive.Update(false, null);
        await f.InDatabase(db =>
        {
            db.AddRange(a, b, branch, new RoleCompanyAssignment(user, role, a.Id),
                new RoleBranchAssignment(user, role, a.Id, branch.Id, DateTimeOffset.UtcNow.AddDays(-1)),
                inactive, new RoleCompanyAssignment(otherUser, role, b.Id));
            return Task.CompletedTask;
        });
        var service = f.Services.GetRequiredService<IOrganizationRoleAssignmentService>();
        Assert.Single(await service.GetAsync(user, a.Id)); // Legacy still excludes branch assignments.
        var all = await service.QueryAsync(new());
        Assert.Equal(4, all.TotalCount);
        Assert.Contains(all.Items, x => x.UserName == "Assignee" && x.RoleName == "Reader" && x.BranchCode == "ONE" && !x.IsEffective);
        Assert.Equal(3, (await service.QueryAsync(new(UserId: user, CompanyId: a.Id))).TotalCount);
        Assert.Equal(1, (await service.QueryAsync(new(UserId: user, IncludeBranchAssignments: false))).TotalCount);
        Assert.Equal(2, (await service.QueryAsync(new(BranchId: branch.Id, IncludeBranchAssignments: false))).TotalCount);
        Assert.Equal(1, (await service.QueryAsync(new(IsActive: false))).TotalCount);
        Assert.Equal(3, (await service.QueryAsync(new(IncludeExpired: false))).TotalCount);
        Assert.Equal(1, (await service.QueryAsync(new(RoleId: otherRole))).TotalCount);
        var first = await service.QueryAsync(new(PageSize: 2));
        var second = await service.QueryAsync(new(PageNumber: 2, PageSize: 2));
        Assert.Equal(4, first.TotalCount); Assert.Equal(2, first.Items.Count); Assert.Equal(2, second.Items.Count);
        Assert.Empty(first.Items.Select(x => x.Id).Intersect(second.Items.Select(x => x.Id)));
        Assert.Equal(1, (await service.QueryAsync(new(PageSize: 0))).PageSize);
        f.Authorizer.Setup(x => x.AuthorizeAsync(OrganizationPermissions.RoleAssignments.Default, null, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException((RamshaResultStatus)403));
        await Assert.ThrowsAsync<RamshaErrorException>(() => service.QueryAsync(new()));
    }
}
