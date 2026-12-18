using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.Permissions.Api;
using Ramsha.Permissions.Contracts;

namespace Ramsha.Tests;

public sealed class PermissionUpdateEndpointTests : IDisposable
{
    private readonly TestServer _server;
    private readonly Mock<IPermissionsService> _service = new();
    private readonly Mock<IPermissionAuditQueryService> _audit = new(MockBehavior.Strict);
    private readonly Mock<IPermissionAuditWriter> _auditWriter = new();
    private readonly Mock<IPermissionManagementAuthorizer> _authorization = new();
    private readonly Mock<IEffectivePermissionsService> _effective = new(MockBehavior.Strict);
    private readonly Mock<IPermissionTargetResolverService> _targets = new(MockBehavior.Strict);

    public PermissionUpdateEndpointTests()
    {
        _auditWriter.Setup(a => a.RecordAsync(It.IsAny<PermissionAuditEntry>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _authorization.Setup(a => a.AuthorizeAsync(It.IsAny<PermissionManagementResource>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _service.Setup(s => s.UpdateAsync(It.IsAny<UpdatePermissionsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(RamshaResults.Success());
        _server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(_service.Object).AddSingleton(_authorization.Object).AddSingleton(_audit.Object).AddSingleton(_auditWriter.Object);
            services.AddSingleton(_effective.Object);
            services.AddSingleton(_targets.Object);
            services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthentication>("test", _ => { });
            services.AddAuthorization();
            services.AddControllers().AddApplicationPart(typeof(PermissionsController).Assembly);
        }).Configure(app =>
        {
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }));
    }

    [Fact]
    public async Task Put_binds_provider_and_mixed_permission_inputs()
    {
        using var client = Client();
        using var response = await client.PutAsJsonAsync("/api/permissions", new UpdatePermissionsRequest("U", "user-1",
            [new("products:create", true), new("products:delete", false)]));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        _service.Verify(s => s.UpdateAsync(It.Is<UpdatePermissionsRequest>(r =>
            r.ProviderName == "U" && r.ProviderKey == "user-1" && r.Permissions.Count == 2 &&
            r.Permissions[0].Name == "products:create" && r.Permissions[0].IsEnabled &&
            r.Permissions[1].Name == "products:delete" && !r.Permissions[1].IsEnabled), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"providerName\":\"U\",\"providerKey\":\"user-1\",\"permissions\":[]}")]
    [InlineData("{\"providerName\":\"U\",\"providerKey\":\"user-1\",\"permissions\":[{\"name\":\"products\"}]}")]
    [InlineData("{\"providerName\":\"U\",\"providerKey\":\"user-1\",\"permissions\":[{\"name\":\"\",\"isEnabled\":true}]}")]
    [InlineData("{\"providerName\":\" \",\"providerKey\":\"user-1\",\"permissions\":[{\"name\":\"products\",\"isEnabled\":true}]}")]
    public async Task Invalid_payloads_are_rejected_before_service_call(string json)
    {
        using var client = Client();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PutAsync("/api/permissions", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _service.Verify(s => s.UpdateAsync(It.IsAny<UpdatePermissionsRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Anonymous_caller_is_rejected()
    {
        using var client = _server.CreateClient();
        using var response = await client.PutAsJsonAsync("/api/permissions", new UpdatePermissionsRequest("U", "user-1", [new("products", true)]));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        _service.Verify(s => s.UpdateAsync(It.IsAny<UpdatePermissionsRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("/api/permissionAuditLogs")]
    [InlineData("/api/permissions/providers")]
    [InlineData("/api/permissions/editor?providerName=R&providerKey=Cashier")]
    [InlineData("/api/permissions/definitions")]
    [InlineData("/api/permissions?providerName=U&providerKey=user-1")]
    [InlineData("/api/permissions/products?providerName=U&providerKey=user-1")]
    public async Task Management_read_routes_require_authentication(string path)
    {
        using var client = _server.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Editor_and_providers_have_literal_routes_and_bind_target_without_conflicting_with_permission_names()
    {
        _service.Setup(s => s.GetProvidersAsync(It.IsAny<CancellationToken>())).ReturnsAsync([new("R", 2)]);
        _service.Setup(s => s.GetEditorAsync("R", "role/a b", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PermissionEditorDto("R", "role/a b", []));
        using var client = Client();
        using var providers = await client.GetAsync("/api/permissions/providers");
        Assert.Equal(HttpStatusCode.OK, providers.StatusCode);
        using var editor = await client.GetAsync("/api/permissions/editor?providerName=R&providerKey=role%2Fa%20b");
        Assert.Equal(HttpStatusCode.OK, editor.StatusCode);
        var dto = await editor.Content.ReadFromJsonAsync<PermissionEditorDto>();
        Assert.Equal("role/a b", dto!.ProviderKey);
        _service.Verify(s => s.GetEditorAsync("R", "role/a b", It.IsAny<CancellationToken>()), Times.Once);
        _service.Verify(s => s.GetAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Endpoint_rejects_denied_management_before_reaching_replaced_application_service()
    {
        _authorization.Setup(a => a.AuthorizeAsync(It.IsAny<PermissionManagementResource>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        using var client = Client();
        using var response = await client.PutAsJsonAsync("/api/permissions", new UpdatePermissionsRequest("U", "user-1", [new("products", true)]));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _service.Verify(s => s.UpdateAsync(It.IsAny<UpdatePermissionsRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("PUT", "Permission.UpdateBatch", true)]
    [InlineData("POST", "Permission.Assign", true)]
    [InlineData("DELETE", "Permission.Revoke", false)]
    public async Task Denied_writes_are_audited_once_with_target_scope_not_actor_headers(string method, string operation, bool enabling)
    {
        var user = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        var key = Ramsha.Permissions.Shared.ScopedPermissionKey.BuildUserCompanyBranch(user, company, branch);
        _authorization.Setup(a => a.AuthorizeAsync(It.IsAny<PermissionManagementResource>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        using var client = Client();
        client.DefaultRequestHeaders.Add("X-Company-Id", Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add("X-Branch-Id", Guid.NewGuid().ToString());
        using var request = new HttpRequestMessage(new HttpMethod(method), method == "PUT" ? "/api/permissions"
            : $"/api/permissions/products?providerName=UCB&providerKey={Uri.EscapeDataString(key)}");
        if (method == "PUT") request.Content = JsonContent.Create(new UpdatePermissionsRequest("UCB", key, [new("products", enabling)]));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _auditWriter.Verify(a => a.RecordAsync(It.Is<PermissionAuditEntry>(e => e.Operation == operation && !e.Succeeded
            && e.ProviderName == "UCB" && e.ProviderKey == key && e.TargetUserId == user && e.CompanyId == company && e.BranchId == branch
            && e.ErrorCode == "Forbidden" && e.Changes != null), CancellationToken.None), Times.Once);
        _auditWriter.VerifyNoOtherCalls(); _service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Successful_endpoint_gate_does_not_duplicate_application_auditing()
    {
        using var client = Client();
        using var response = await client.PutAsJsonAsync("/api/permissions", new UpdatePermissionsRequest("U", "user-1", [new("products", true)]));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        _auditWriter.VerifyNoOtherCalls(); // Only the actual application mutation path owns success audit records.
    }

    [Fact]
    public async Task Effective_and_target_routes_use_injected_services_without_an_activation_flag()
    {
        _effective.Setup(s => s.GetForCurrentUserAsync(It.IsAny<EffectivePermissionsRequest?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SuccessResult<EffectivePermissionsSnapshotDto>(new("user", null, null, "global", "revision", DateTime.UtcNow, [], [], [], false, [], [])));
        _targets.Setup(s => s.GetOptionsAsync(null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SuccessResult<PermissionTargetOptionsDto>(new([], [], [], ["U", "R"], true)));
        using var client = Client();
        using var effective = await client.GetAsync("/api/permissions/effective");
        Assert.Equal(HttpStatusCode.OK, effective.StatusCode); Assert.True(effective.Headers.CacheControl?.NoStore);
        using var post = await client.PostAsJsonAsync("/api/permissions/effective", new EffectivePermissionsRequest());
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);
        using var targets = await client.GetAsync("/api/permissions/targets/options");
        Assert.Equal(HttpStatusCode.OK, targets.StatusCode); Assert.True(targets.Headers.CacheControl?.NoStore);
        _effective.Verify(s => s.GetForCurrentUserAsync(It.IsAny<EffectivePermissionsRequest?>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        _targets.VerifyAll();
    }

    [Fact]
    public async Task Separate_audit_controller_preserves_route_filter_binding_and_no_store()
    {
        var user = Guid.NewGuid(); var role = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        _audit.Setup(s => s.GetListAsync(It.Is<PermissionAuditLogFilter>(f => f.ProviderName == "UC"
            && f.TargetUserId == user && f.TargetRoleId == role && f.CompanyId == company && f.BranchId == branch && f.Take == 12),
            It.IsAny<CancellationToken>())).ReturnsAsync(new SuccessResult<IReadOnlyList<PermissionAuditLogDto>>([]));
        using var client = Client();
        using var response = await client.GetAsync($"/api/permissionAuditLogs?providerName=UC&targetUserId={user}&targetRoleId={role}&companyId={company}&branchId={branch}&take=12");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        _authorization.Verify(a => a.AuthorizeAsync(It.Is<PermissionManagementResource>(r => r.Operation == PermissionManagementOperation.ReadCatalog),
            It.IsAny<CancellationToken>()), Times.Once);
        _audit.VerifyAll();
        _service.Verify(s => s.GetAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Separate_audit_controller_denies_before_querying_logs()
    {
        _authorization.Setup(a => a.AuthorizeAsync(It.IsAny<PermissionManagementResource>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RamshaErrorException(RamshaResultStatus.Forbidden));
        using var client = Client();
        using var response = await client.GetAsync("/api/permissionAuditLogs");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _audit.VerifyNoOtherCalls();
    }

    private HttpClient Client()
    {
        var client = _server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", "administrator");
        return client;
    }

    // Test-only authentication: real hosts must use their own trusted authentication
    // and an administrator/default policy for permission-management access.
    private sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.ContainsKey("X-Test-User")) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "admin") }, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    public void Dispose() => _server.Dispose();
}
