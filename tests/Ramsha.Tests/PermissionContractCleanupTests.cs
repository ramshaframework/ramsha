using Ramsha.Common.Domain;
using Ramsha.Permissions.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Moq;
using Ramsha.Organization.Contracts;
using Ramsha.Permissions.Api;
using Ramsha.Permissions.Application;
using Ramsha.Permissions.Contracts;
using Ramsha.Permissions.Organization;

namespace Ramsha.Tests;

public class PermissionContractCleanupTests
{
    [Fact]
    public void Contracts_do_not_own_fallback_implementations_or_mix_identity_and_scope_queries()
    {
        Assert.Equal(typeof(ICurrentOrganization).Assembly, typeof(IUserFinder<>).Assembly);
        Assert.Equal(typeof(ICurrentOrganization).Assembly, typeof(IRoleFinder<>).Assembly);
        Assert.DoesNotContain(typeof(IUserFinder<Guid>).GetMethods().Concat(typeof(IRoleFinder<Guid>).GetMethods()), method =>
            method.GetParameters().Any(p => p.Name is "companyId" or "branchId"));
        Assert.DoesNotContain(typeof(PermissionAuditWriter).GetConstructors().Single().GetParameters(),
            p => p.ParameterType == typeof(WorkspacePermissionManagementAuthorizer));
        var method = typeof(IEffectivePermissionsService).GetMethods().Single();
        Assert.Equal(new[] { typeof(EffectivePermissionsRequest), typeof(CancellationToken) }, method.GetParameters().Select(p => p.ParameterType));
        Assert.Equal("permissions", new PermissionManagementOptions().PermissionName);
        Assert.Empty(new PermissionManagementOptions().GlobalOnlyPermissions);
    }

    [Fact]
    public async Task Scope_role_adapter_delegates_live_queries_with_the_exact_scope_and_cancellation()
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid(); var role = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource(); var token = cancellation.Token;
        var reader = new Mock<IOrganizationRoleAssignmentReader>(MockBehavior.Strict);
        reader.Setup(x => x.FindBranchRoleIdsAsync(user, company, branch, token)).ReturnsAsync(new[] { role });
        var users = new Mock<IUserFinder<Guid>>(MockBehavior.Strict);
        users.Setup(x => x.HasRoleAsync(user, role, token)).ReturnsAsync(true);
        var adapter = new OrganizationPermissionRoleAssignments(reader.Object, users.Object);
        Assert.Equal(new[] { role }, await adapter.FindBranchRoleIdsAsync(user, company, branch, token));
        Assert.True(await adapter.HasActiveRoleAssignmentAsync(user, role, token));
        reader.VerifyAll(); users.VerifyAll();
        var fallback = new DefaultPermissionRoleAssignments();
        Assert.Empty(await fallback.FindBranchRoleIdsAsync(user, company, branch));
        Assert.True(await fallback.HasActiveRoleAssignmentAsync(user, role)); // Unknown membership cannot bypass the self-escalation ceiling.
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(false, 3)]
    [InlineData(false, 4)]
    public async Task Api_normalizes_scope_before_calling_the_transport_independent_application_contract(bool post, int mode)
    {
        var headerCompany = Guid.NewGuid(); var headerBranch = Guid.NewGuid();
        var explicitCompany = Guid.NewGuid(); var explicitBranch = Guid.NewGuid();
        EffectivePermissionsRequest? captured = null; CancellationToken capturedToken = default;
        var service = new Mock<IEffectivePermissionsService>(MockBehavior.Strict);
        RamshaResult<EffectivePermissionsSnapshotDto> response = new EffectivePermissionsSnapshotDto(
            "user", null, null, "global", "revision", DateTime.UtcNow, [], [], [], false, [], []);
        service.Setup(x => x.GetForCurrentUserAsync(It.IsAny<EffectivePermissionsRequest?>(), It.IsAny<CancellationToken>()))
            .Callback((EffectivePermissionsRequest? request, CancellationToken token) => { captured = request; capturedToken = token; })
            .ReturnsAsync(response);
        using var services = new ServiceCollection().AddOptions().Configure<PermissionWorkspaceOptions>(o => o.Enabled = true)
            .AddSingleton(service.Object).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        if (mode != 4)
        {
            http.Request.Headers["X-Company-Id"] = headerCompany.ToString("D");
            http.Request.Headers["X-Branch-Id"] = headerBranch.ToString("D");
        }
        var controller = new PermissionWorkspaceController(services) { ControllerContext = new ControllerContext { HttpContext = http } };
        var request = mode is 1 or 2 or 3 ? new EffectivePermissionsRequest
        {
            CompanyId = mode is 1 or 3 ? explicitCompany : null,
            BranchId = mode is 2 or 3 ? explicitBranch : null,
            Permissions = ["test:read"]
        } : null;
        using var cancellation = new CancellationTokenSource();
        if (post) await controller.GetEffectivePost(request, cancellation.Token);
        else await controller.GetEffectiveGet(request?.CompanyId, request?.BranchId, cancellation.Token);
        Assert.NotNull(captured);
        Assert.Equal(mode == 4 ? (Guid?)null : mode is 1 or 3 ? explicitCompany : headerCompany, captured.CompanyId);
        Assert.Equal(mode is 1 or 4 ? (Guid?)null : mode is 2 or 3 ? explicitBranch : headerBranch, captured.BranchId);
        if (post && request is not null) { Assert.Equal(request.Permissions, captured.Permissions); Assert.NotSame(request, captured); }
        Assert.Equal(cancellation.Token, capturedToken);
        Assert.Contains("no-store", http.Response.Headers.CacheControl.ToString());
        service.VerifyAll();
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("duplicate")]
    public async Task Invalid_scope_headers_never_reach_the_application_service(string value)
    {
        var service = new Mock<IEffectivePermissionsService>(MockBehavior.Strict);
        using var services = new ServiceCollection().AddSingleton(service.Object).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Headers["X-Company-Id"] = value == "duplicate" ? new StringValues(new[] { Guid.NewGuid().ToString(), Guid.NewGuid().ToString() }) : value;
        var controller = new PermissionWorkspaceController(services) { ControllerContext = new ControllerContext { HttpContext = http } };
        Assert.IsType<BadRequestObjectResult>((await controller.GetEffectivePost(null, default)).Result);
        Assert.IsType<BadRequestObjectResult>((await controller.GetEffectiveGet(null, null, default)).Result);
        service.VerifyNoOtherCalls();
    }
}
