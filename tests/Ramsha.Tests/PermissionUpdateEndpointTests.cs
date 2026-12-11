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
    private readonly Mock<IPermissionManagementAuthorizer> _authorization = new();

    public PermissionUpdateEndpointTests()
    {
        _authorization.Setup(a => a.AuthorizeAsync(It.IsAny<PermissionManagementResource>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _service.Setup(s => s.UpdateAsync(It.IsAny<UpdatePermissionsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(RamshaResults.Success());
        _server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(_service.Object).AddSingleton(_authorization.Object).AddSingleton(_audit.Object);
            services.Configure<PermissionManagementOptions>(o => o.Enabled = true);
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
    [InlineData("/api/permissions/audit-logs")]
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

    [Fact]
    public async Task Separate_audit_controller_preserves_route_filter_binding_and_no_store()
    {
        var user = Guid.NewGuid(); var role = Guid.NewGuid(); var company = Guid.NewGuid(); var branch = Guid.NewGuid();
        _audit.Setup(s => s.GetListAsync(It.Is<PermissionAuditLogFilter>(f => f.ProviderName == "UC"
            && f.TargetUserId == user && f.TargetRoleId == role && f.CompanyId == company && f.BranchId == branch && f.Take == 12),
            It.IsAny<CancellationToken>())).ReturnsAsync(new SuccessResult<IReadOnlyList<PermissionAuditLogDto>>([]));
        using var client = Client();
        using var response = await client.GetAsync($"/api/permissions/audit-logs?providerName=UC&targetUserId={user}&targetRoleId={role}&companyId={company}&branchId={branch}&take=12");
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
        using var response = await client.GetAsync("/api/permissions/audit-logs");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        _audit.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Disabled_audit_feature_does_not_resolve_the_optional_query_service()
    {
        using var services = new ServiceCollection().AddOptions().BuildServiceProvider();
        var controller = new PermissionAuditLogsController(services)
        { ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() } };
        var error = await Assert.ThrowsAsync<RamshaErrorException>(() => controller.GetAuditLogs(new(), CancellationToken.None));
        Assert.Equal(RamshaResultStatus.NotFound, error.Status);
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
