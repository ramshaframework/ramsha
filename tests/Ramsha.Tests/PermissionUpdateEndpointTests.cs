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

    public PermissionUpdateEndpointTests()
    {
        _service.Setup(s => s.UpdateAsync(It.IsAny<UpdatePermissionsRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(RamshaResults.Success());
        _server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddSingleton(_service.Object);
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
