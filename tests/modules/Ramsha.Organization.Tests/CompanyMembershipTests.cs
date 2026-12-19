using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.Application;
using Ramsha.Organization.Contracts;
using Ramsha.Organization.Domain;
using Ramsha.Organization.Persistence;
using Ramsha.Organization.Shared;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public partial class OrganizationTests
{
    private sealed class MembershipDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly WebApplication app;
        private readonly IServiceScope scope;
        public Dictionary<Guid, UserInfo<Guid>> Users { get; } = [];
        public Dictionary<Guid, RoleInfo<Guid>> Roles { get; } = [];
        public Mock<IUserFinder<Guid>> UserFinder { get; } = new();
        public Mock<IRoleFinder<Guid>> RoleFinder { get; } = new();
        public Mock<IOrganizationManagementAuthorizer> Authorizer { get; } = new();
        public Mock<IPermissionRevisionInvalidator> Revisions { get; } = new();
        public IServiceProvider Services => scope.ServiceProvider;
        public IUnitOfWorkManager Work => Services.GetRequiredService<IUnitOfWorkManager>();
        public ICompanyMembershipService Members => Services.GetRequiredService<ICompanyMembershipService>();
        public ICompanyMembershipQueryService Queries => Services.GetRequiredService<ICompanyMembershipQueryService>();

        public MembershipDatabase(IOrganizationRoleAssignmentPolicy? policy = null, Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor? interceptor = null)
        {
            UserFinder.Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid id, CancellationToken _) => Users.GetValueOrDefault(id));
            UserFinder.Setup(x => x.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid id, CancellationToken _) => Users.ContainsKey(id));
            UserFinder.Setup(x => x.FindByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) =>
                    (IReadOnlyList<UserInfo<Guid>>)ids.Where(Users.ContainsKey).Select(id => Users[id]).ToArray());
            UserFinder.Setup(x => x.SearchAsync(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string? search, int take, CancellationToken _) => (IReadOnlyList<UserInfo<Guid>>)
                    Users.Values.Where(x => search is null || x.UserName!.Contains(search)).Take(take).ToArray());
            RoleFinder.Setup(x => x.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid id, CancellationToken _) => Roles.GetValueOrDefault(id));
            RoleFinder.Setup(x => x.FindByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) =>
                    (IReadOnlyList<RoleInfo<Guid>>)ids.Where(Roles.ContainsKey).Select(id => Roles[id]).ToArray());
            RoleFinder.Setup(x => x.SearchAsync(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string? search, int take, CancellationToken _) => (IReadOnlyList<RoleInfo<Guid>>)
                    Roles.Values.Where(x => search is null || x.Name!.Contains(search)).Take(take).ToArray());
            Authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            var builder = WebApplication.CreateBuilder();
            builder.Configuration["ConnectionStrings:Organization"] = "Data Source=:memory:";
            builder.Services.AddRamsha(r => r.AddOrganization());
            builder.Services.AddSingleton(UserFinder.Object);
            builder.Services.AddSingleton(RoleFinder.Object);
            builder.Services.AddSingleton(Authorizer.Object);
            builder.Services.AddSingleton(Revisions.Object);
            if (policy is not null) builder.Services.AddSingleton(policy);
            builder.Services.AddScoped(_ =>
            {
                var options = new DbContextOptionsBuilder<ReplacementOrganizationContext>().UseSqlite(connection);
                if (interceptor is not null) options.AddInterceptors(interceptor);
                return options.Options;
            });
            builder.Services.AddRamshaDbContext<ReplacementOrganizationContext>(o => o.ReplaceDbContext<IOrganizationDbContext>());
            app = builder.Build(); scope = app.Services.CreateScope();
        }

        public async Task Initialize()
        {
            await connection.OpenAsync();
            await InDatabase(db => db.Database.EnsureCreatedAsync());
        }

        public async Task InDatabase(Func<ReplacementOrganizationContext, Task> action)
        {
            using var unit = Work.Begin(new UnitOfWorkOptions(), requiresNew: true);
            var db = (ReplacementOrganizationContext)await Services.GetRequiredService<IDbContextProvider<IOrganizationDbContext>>().GetDbContextAsync();
            await action(db);
            await unit.CompleteAsync();
        }

        public Guid AddUser(string name = "Ahmed")
        {
            var id = Guid.NewGuid(); Users.Add(id, new(id, name, name + "@example.com")); return id;
        }
        public Guid AddRole(string name = "Accountant")
        {
            var id = Guid.NewGuid(); Roles.Add(id, new(id, name)); return id;
        }
        public async ValueTask DisposeAsync()
        {
            scope.Dispose(); await app.DisposeAsync(); await connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Membership_page_is_database_paged_explicit_only_and_bulk_enriched_using_replacement_context()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var other = new Company("b", "B");
        var branch = new Branch(company.Id, "1", "One"); var role = f.AddRole();
        var ids = Enumerable.Range(0, 6).Select(i => f.AddUser("User" + i)).ToArray();
        var globalOnly = f.AddUser("Global");
        await f.InDatabase(db =>
        {
            db.AddRange(company, other, branch, new GlobalOrganizationAccess(globalOnly));
            foreach (var id in ids) db.Add(new UserCompanyAccess(id, company.Id, BranchAccessMode.AllBranches));
            db.Add(new UserCompanyAccess(f.AddUser("Other"), other.Id, BranchAccessMode.AllBranches));
            db.Add(new RoleCompanyAssignment(ids[0], role, company.Id));
            db.Add(new RoleBranchAssignment(ids[0], role, company.Id, branch.Id));
            return Task.CompletedTask;
        });
        var first = await f.Queries.GetMembersAsync(company.Id, new(PageSize: 2));
        var second = await f.Queries.GetMembersAsync(company.Id, new(PageNumber: 2, PageSize: 2));
        Assert.Equal(6, first.TotalCount); Assert.Equal(2, first.Items.Count);
        Assert.Empty(first.Items.Select(x => x.UserId).Intersect(second.Items.Select(x => x.UserId)));
        Assert.DoesNotContain(first.Items.Concat(second.Items), x => x.UserId == globalOnly);
        Assert.All(first.Items, x => Assert.NotNull(x.User));
        f.UserFinder.Verify(x => x.FindByIdsAsync(It.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2), It.IsAny<CancellationToken>()), Times.Exactly(2));
        var filtered = await f.Queries.GetMembersAsync(company.Id, new(RoleId: role));
        Assert.Equal(ids[0], Assert.Single(filtered.Items).UserId);
        Assert.Equal(2, filtered.Items[0].Roles.Count);
        Assert.All(filtered.Items[0].Roles, x => Assert.Equal("Accountant", x.RoleName));
        var globalDetail = await f.Queries.GetMemberAsync(company.Id, globalOnly);
        Assert.True(globalDetail.HasGlobalAccess); Assert.False(globalDetail.HasExplicitMembership);
    }

    [Fact]
    public async Task Add_member_unions_access_preserves_roles_and_is_safe_to_repeat_sequentially()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var first = new Branch(company.Id, "1", "One"); var second = new Branch(company.Id, "2", "Two");
        var user = f.AddUser(); var role = f.AddRole();
        await f.InDatabase(db =>
        {
            db.AddRange(company, first, second, new UserCompanyAccess(user, company.Id, BranchAccessMode.SelectedBranches),
                new UserBranchAccess(user, company.Id, first.Id)); return Task.CompletedTask;
        });
        var input = new AddCompanyMemberInput(user, BranchAccessMode.SelectedBranches, [second.Id], [new(role, second.Id)]);
        await f.Members.AddAsync(company.Id, input);
        await f.Members.AddAsync(company.Id, input);
        var detail = await f.Queries.GetMemberAsync(company.Id, user);
        Assert.Equal(2, detail.Branches.Count); Assert.Single(detail.Roles);
        Assert.Equal(second.Id, detail.Roles[0].Assignment.BranchId);
        Assert.False(detail.HasGlobalAccess);
        // Adding a company-wide assignment explicitly upgrades access, never creates an Identity UserRole.
        await f.Members.AddAsync(company.Id, new(user, BranchAccessMode.AllBranches, Roles: [new(role)]));
        await f.Members.AddAsync(company.Id, new(user, BranchAccessMode.SelectedBranches, [first.Id]));
        detail = await f.Queries.GetMemberAsync(company.Id, user);
        Assert.Equal(BranchAccessMode.AllBranches, detail.BranchAccessMode); Assert.Equal(2, detail.Roles.Count);
        f.UserFinder.Verify(x => x.HasRoleAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task A_failed_role_policy_rolls_back_the_already_flushed_membership_and_does_not_invalidate()
    {
        var policy = new Mock<IOrganizationRoleAssignmentPolicy>();
        policy.Setup(x => x.AuthorizeWriteAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid?>(), true, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        await using var f = new MembershipDatabase(policy.Object); await f.Initialize();
        var company = new Company("a", "A"); var user = f.AddUser(); var role = f.AddRole();
        await f.InDatabase(db => { db.Add(company); return Task.CompletedTask; });
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(company.Id,
            new(user, BranchAccessMode.AllBranches, Roles: [new(role)])));
        await f.InDatabase(async db =>
        {
            Assert.Empty(await db.UserCompanyAccesses.ToArrayAsync());
            Assert.Empty(await db.RoleCompanyAssignments.ToArrayAsync());
        });
        f.Revisions.VerifyNoOtherCalls();
        policy.Verify(x => x.OnCommittedAsync(It.IsAny<string>(), It.IsAny<OrganizationRoleAssignmentDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Preview_replacement_and_removal_keep_roles_and_global_access_and_reject_stale_versions()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var branch = new Branch(company.Id, "1", "One");
        var user = f.AddUser(); var role = f.AddRole(); var assignment = new RoleCompanyAssignment(user, role, company.Id);
        await f.InDatabase(db =>
        {
            db.AddRange(company, branch, new UserCompanyAccess(user, company.Id, BranchAccessMode.AllBranches),
                new GlobalOrganizationAccess(user), assignment); return Task.CompletedTask;
        });
        var replacement = new SetCompanyAccessRequest(BranchAccessMode.SelectedBranches, [branch.Id]);
        var preview = await f.Members.PreviewAccessChangeAsync(company.Id, user, replacement);
        Assert.True(preview.ReducesExplicitAccess); Assert.True(preview.HasGlobalAccess);
        Assert.Contains(assignment.Id, preview.PotentiallyAffectedRoleAssignmentIds);
        await f.Members.UpdateAccessAsync(company.Id, user, new(replacement.BranchAccessMode, replacement.BranchIds, preview.AccessVersion));
        var stale = await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.UpdateAccessAsync(company.Id, user,
            new(BranchAccessMode.AllBranches, null, preview.AccessVersion)));
        Assert.Equal(RamshaResultStatus.Conflict, stale.Status);
        await f.Members.RemoveAsync(company.Id, user);
        await f.Members.RemoveAsync(company.Id, user);
        var detail = await f.Queries.GetMemberAsync(company.Id, user);
        Assert.False(detail.HasExplicitMembership); Assert.True(detail.HasGlobalAccess); Assert.Single(detail.Roles);
        Assert.Empty((await f.Queries.GetMembersAsync(company.Id, new())).Items);
        var retained = await f.Services.GetRequiredService<ICompanyRoleQueryService>().GetMembersAsync(company.Id, role);
        Assert.False(Assert.Single(retained.Items).HasExplicitMembership);
    }

    [Fact]
    public async Task Existing_inactive_role_is_not_silently_reactivated_and_merged_access_rolls_back()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var user = f.AddUser(); var role = f.AddRole();
        var assignment = new RoleCompanyAssignment(user, role, company.Id); assignment.Update(false, null);
        await f.InDatabase(db => { db.AddRange(company, assignment); return Task.CompletedTask; });
        var error = await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(company.Id,
            new(user, BranchAccessMode.AllBranches, Roles: [new(role)])));
        Assert.Equal(RamshaResultStatus.Conflict, error.Status);
        var detail = await f.Queries.GetMemberAsync(company.Id, user);
        Assert.False(detail.HasExplicitMembership); Assert.False(Assert.Single(detail.Roles).Assignment.IsActive);
        f.Revisions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Membership_reads_and_writes_authorize_before_querying_data()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        f.Authorizer.Setup(x => x.AuthorizeAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        var company = Guid.NewGuid(); var user = Guid.NewGuid();
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetMembersAsync(company, new()));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.SearchUsersAsync(company));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetBranchesAsync(company));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetMemberAsync(company, user));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(company, new(user, BranchAccessMode.AllBranches)));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.RemoveAsync(company, user));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.PreviewAccessChangeAsync(company, user, new(BranchAccessMode.AllBranches, null)));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.UpdateAccessAsync(company, user, new(BranchAccessMode.AllBranches, null, "stale")));
        f.UserFinder.VerifyNoOtherCalls(); f.Revisions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Membership_queries_validate_paging_and_reject_foreign_branches_before_reading_a_page()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var other = new Company("b", "B"); var foreign = new Branch(other.Id, "1", "Foreign");
        await f.InDatabase(db => { db.AddRange(company, other, foreign); return Task.CompletedTask; });
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetMembersAsync(company.Id, new(PageSize: 101)));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetMembersAsync(company.Id, new(PageNumber: int.MaxValue)));
        var error = await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.GetMembersAsync(company.Id, new(BranchId: foreign.Id)));
        Assert.Equal(RamshaResultStatus.NotFound, error.Status);
    }
    [Fact]
    public async Task Membership_candidate_and_role_pickers_are_bounded_and_branches_are_company_scoped()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var other = new Company("b", "B");
        var first = new Branch(company.Id, "1", "One"); var foreign = new Branch(other.Id, "2", "Foreign");
        f.AddUser("Ahmed"); f.AddUser("Sara"); var role = f.AddRole();
        await f.InDatabase(db => { db.AddRange(company, other, first, foreign); return Task.CompletedTask; });
        Assert.Single(await f.Queries.SearchUsersAsync(company.Id, "Ahmed", 1));
        Assert.Equal(first.Id, Assert.Single(await f.Queries.GetBranchesAsync(company.Id)).Id);
        var roles = f.Services.GetRequiredService<ICompanyRoleQueryService>();
        Assert.Equal(role, Assert.Single(await roles.SearchRolesAsync(company.Id, take: 1)).Id);
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Queries.SearchUsersAsync(company.Id, take: 101));
        await Assert.ThrowsAsync<RamshaErrorException>(() => roles.SearchRolesAsync(company.Id, take: 101));
    }

    [Fact]
    public async Task Membership_composition_joins_ambient_transaction_and_notifies_only_after_outer_commit()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var user = f.AddUser();
        await f.InDatabase(db => { db.Add(company); return Task.CompletedTask; });
        using (var unit = f.Work.Begin(new UnitOfWorkOptions { IsTransactional = true }))
        {
            await f.Members.AddAsync(company.Id, new(user, BranchAccessMode.AllBranches));
            f.Revisions.VerifyNoOtherCalls();
            await unit.CompleteAsync();
        }
        f.Revisions.Verify(x => x.BumpUserAsync(user, CancellationToken.None), Times.AtLeastOnce);
        Assert.True((await f.Queries.GetMemberAsync(company.Id, user)).HasExplicitMembership);
    }

    [Fact]
    public async Task A_later_assignment_failure_rolls_back_earlier_roles_and_branch_access()
    {
        var blockedRole = Guid.NewGuid();
        var policy = new Mock<IOrganizationRoleAssignmentPolicy>();
        policy.Setup(x => x.AuthorizeWriteAsync(It.IsAny<Guid>(), blockedRole, It.IsAny<Guid>(),
                It.IsAny<Guid?>(), true, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        await using var f = new MembershipDatabase(policy.Object); await f.Initialize();
        var company = new Company("a", "A"); var branch = new Branch(company.Id, "1", "One");
        var user = f.AddUser(); var allowedRole = f.AddRole(); f.Roles.Add(blockedRole, new(blockedRole, "Blocked"));
        await f.InDatabase(db => { db.AddRange(company, branch); return Task.CompletedTask; });
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(company.Id,
            new(user, BranchAccessMode.SelectedBranches, [branch.Id], [new(allowedRole, branch.Id), new(blockedRole, branch.Id)])));
        await f.InDatabase(async db =>
        {
            Assert.Empty(await db.UserCompanyAccesses.ToArrayAsync());
            Assert.Empty(await db.UserBranchAccesses.ToArrayAsync());
            Assert.Empty(await db.RoleBranchAssignments.ToArrayAsync());
        });
        f.Revisions.VerifyNoOtherCalls();
        policy.Verify(x => x.OnCommittedAsync(It.IsAny<string>(), It.IsAny<OrganizationRoleAssignmentDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Add_rejects_foreign_branch_and_company_role_without_company_wide_access()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("a", "A"); var other = new Company("b", "B");
        var branch = new Branch(company.Id, "1", "One"); var foreign = new Branch(other.Id, "2", "Foreign");
        var user = f.AddUser(); var role = f.AddRole();
        await f.InDatabase(db => { db.AddRange(company, other, branch, foreign); return Task.CompletedTask; });
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(company.Id,
            new(user, BranchAccessMode.SelectedBranches, [foreign.Id])));
        await Assert.ThrowsAsync<RamshaErrorException>(() => f.Members.AddAsync(company.Id,
            new(user, BranchAccessMode.SelectedBranches, [branch.Id], [new(role)])));
        Assert.False((await f.Queries.GetMemberAsync(company.Id, user)).HasExplicitMembership);
    }

    [Fact]
    public void Membership_public_contracts_use_organization_DTOs_instead_of_domain_read_models()
    {
        Assert.Equal(typeof(CompanyMemberUserDto), typeof(CompanyMemberDto).GetProperty(nameof(CompanyMemberDto.User))!.PropertyType);
        Assert.Equal(typeof(Task<IReadOnlyList<CompanyMemberUserDto>>),
            typeof(ICompanyMembershipQueryService).GetMethod(nameof(ICompanyMembershipQueryService.SearchUsersAsync))!.ReturnType);
        Assert.Equal(typeof(Task<IReadOnlyList<CompanyRoleOptionDto>>),
            typeof(ICompanyRoleQueryService).GetMethod(nameof(ICompanyRoleQueryService.SearchRolesAsync))!.ReturnType);
        Assert.Same(typeof(ICompanyMembershipQueryService).Assembly, typeof(CompanyMemberUserDto).Assembly);
        Assert.Same(typeof(ICompanyRoleQueryService).Assembly, typeof(CompanyRoleOptionDto).Assembly);
        Assert.DoesNotContain(typeof(ICompanyMembershipQueryService).Assembly.GetReferencedAssemblies(),
            reference => reference.Name == "Ramsha.Common.Domain");
        Assert.Equal(typeof(Task<IReadOnlyList<CompanyMemberUserDto>>),
            typeof(Ramsha.Organization.Api.CompanyMembershipsController).GetMethod("Candidates")!.ReturnType);
        Assert.Equal(typeof(Task<IReadOnlyList<CompanyRoleOptionDto>>),
            typeof(Ramsha.Organization.Api.CompanyRolesController).GetMethod("Search")!.ReturnType);
    }

    [Fact]
    public async Task Membership_user_and_role_mapping_preserves_the_public_metadata_fields()
    {
        await using var f = new MembershipDatabase(); await f.Initialize();
        var company = new Company("dto", "DTO"); var userId = f.AddUser("MappedUser"); var roleId = f.AddRole("MappedRole");
        f.Users[userId] = f.Users[userId] with { IsLockedOut = true };
        f.Roles[roleId] = f.Roles[roleId] with { IsDefault = true, IsSystem = true };
        await f.InDatabase(db =>
        {
            db.AddRange(company, new UserCompanyAccess(userId, company.Id, BranchAccessMode.AllBranches));
            return Task.CompletedTask;
        });
        var expectedUser = new CompanyMemberUserDto(userId, "MappedUser", "MappedUser@example.com", true);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(f.Users[userId]),
            System.Text.Json.JsonSerializer.Serialize(expectedUser));
        Assert.Equal(expectedUser, Assert.Single(await f.Queries.SearchUsersAsync(company.Id, "MappedUser")));
        Assert.Equal(expectedUser, (await f.Queries.GetMemberAsync(company.Id, userId)).User);
        Assert.Equal(expectedUser, Assert.Single((await f.Queries.GetMembersAsync(company.Id, new())).Items).User);
        var roleQueries = f.Services.GetRequiredService<ICompanyRoleQueryService>();
        Assert.Equal(new CompanyRoleOptionDto(roleId, "MappedRole", true, true),
            Assert.Single(await roleQueries.SearchRolesAsync(company.Id, "MappedRole")));
    }

}
