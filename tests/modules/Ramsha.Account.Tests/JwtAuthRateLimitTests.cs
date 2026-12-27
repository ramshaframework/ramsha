using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Ramsha.Account.Auth.JwtAuth;
using Ramsha.AspNetCore.Mvc;

namespace Ramsha.Tests;

public sealed class JwtAuthRateLimitTests
{
    [Fact]
    public async Task Login_limits_are_partitioned_by_address_and_normalized_username()
    {
        var options = Options.Create(new JwtAuthRateLimitOptions
        {
            LoginPermitLimit = 10, LoginPerUserPermitLimit = 1, RefreshPermitLimit = 1,
            LoginWindow = TimeSpan.FromMinutes(1), RefreshWindow = TimeSpan.FromMinutes(1)
        });
        using var limiter = new JwtAuthRateLimiter(options, NullLogger<JwtAuthRateLimiter>.Instance);
        var first = Context("192.0.2.1");
        var second = Context("192.0.2.2");

        Assert.True((await limiter.AcquireAsync(first, JwtAuthRateLimitOperation.Authenticate, " Alice ")).Allowed);
        var denied = await limiter.AcquireAsync(second, JwtAuthRateLimitOperation.Authenticate, "alice");
        Assert.False(denied.Allowed);
        Assert.Equal("account", denied.Partition);
        Assert.NotNull(denied.RetryAfter);
        Assert.True(denied.RetryAfter.Value > TimeSpan.Zero);
        Assert.True((await limiter.AcquireAsync(first, JwtAuthRateLimitOperation.Authenticate, "bob")).Allowed);
        Assert.True((await limiter.AcquireAsync(first, JwtAuthRateLimitOperation.Authenticate, "caf\u00e9")).Allowed);
        Assert.False((await limiter.AcquireAsync(second, JwtAuthRateLimitOperation.Authenticate, "cafe\u0301")).Allowed);
        Assert.True((await limiter.AcquireAsync(first, JwtAuthRateLimitOperation.Refresh)).Allowed);
        Assert.False((await limiter.AcquireAsync(first, JwtAuthRateLimitOperation.Refresh)).Allowed);
        Assert.True((await limiter.AcquireAsync(second, JwtAuthRateLimitOperation.Refresh)).Allowed);
    }

    [Fact]
    public async Task Address_limit_is_independent_and_disabled_options_allow_all_requests()
    {
        var options = Options.Create(new JwtAuthRateLimitOptions { LoginPermitLimit = 1, LoginPerUserPermitLimit = 10 });
        using var limiter = new JwtAuthRateLimiter(options, NullLogger<JwtAuthRateLimiter>.Instance);
        var context = Context("192.0.2.10");
        Assert.True((await limiter.AcquireAsync(context, JwtAuthRateLimitOperation.Authenticate, "first")).Allowed);
        var denied = await limiter.AcquireAsync(context, JwtAuthRateLimitOperation.Authenticate, "second");
        Assert.False(denied.Allowed);
        Assert.Equal("address", denied.Partition);
        Assert.True((await limiter.AcquireAsync(Context("192.0.2.11"), JwtAuthRateLimitOperation.Authenticate, "second")).Allowed);

        using var disabled = new JwtAuthRateLimiter(Options.Create(new JwtAuthRateLimitOptions { Enabled = false }), NullLogger<JwtAuthRateLimiter>.Instance);
        for (var index = 0; index < 20; index++) Assert.True((await disabled.AcquireAsync(context, JwtAuthRateLimitOperation.Authenticate, "same")).Allowed);
    }

    [Fact]
    public async Task Filter_returns_429_and_retry_after_before_the_action_executes()
    {
        var options = Options.Create(new JwtAuthRateLimitOptions { LoginPermitLimit = 1, LoginPerUserPermitLimit = 10 });
        using var limiter = new JwtAuthRateLimiter(options, NullLogger<JwtAuthRateLimiter>.Instance);
        using var services = new ServiceCollection().AddSingleton(limiter).BuildServiceProvider();
        var filter = new JwtAuthRateLimitAttribute(JwtAuthRateLimitOperation.Authenticate);
        var first = ActionContext(services, "alice");
        var second = ActionContext(services, "bob");
        var called = 0;
        ActionExecutionDelegate next = () =>
        {
            called++;
            return Task.FromResult(new ActionExecutedContext(first, new List<IFilterMetadata>(), new object()));
        };

        await filter.OnActionExecutionAsync(first, next);
        await filter.OnActionExecutionAsync(second, next);

        Assert.Equal(1, called);
        var result = Assert.IsType<RamshaActionResult>(second.Result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, result.StatusCode);
        Assert.True(int.TryParse(second.HttpContext.Response.Headers["Retry-After"], out var retry));
        Assert.True(retry > 0);
    }

    [Fact]
    public async Task Resource_and_action_filters_charge_the_address_once_and_reject_before_binding_when_exhausted()
    {
        var options = Options.Create(new JwtAuthRateLimitOptions { LoginPermitLimit = 1, LoginPerUserPermitLimit = 10 });
        using var limiter = new JwtAuthRateLimiter(options, NullLogger<JwtAuthRateLimiter>.Instance);
        using var services = new ServiceCollection().AddSingleton(limiter).BuildServiceProvider();
        var filter = new JwtAuthRateLimitAttribute(JwtAuthRateLimitOperation.Authenticate);
        var first = ActionContext(services, "alice");
        var firstResource = new ResourceExecutingContext(first, new List<IFilterMetadata>(), []);
        var second = ActionContext(services, "bob");
        var secondResource = new ResourceExecutingContext(second, new List<IFilterMetadata>(), []);
        var resources = 0;
        var actions = 0;
        ResourceExecutionDelegate nextResource = () =>
        {
            resources++;
            return Task.FromResult(new ResourceExecutedContext(first, new List<IFilterMetadata>()));
        };
        ActionExecutionDelegate nextAction = () =>
        {
            actions++;
            return Task.FromResult(new ActionExecutedContext(first, new List<IFilterMetadata>(), new object()));
        };

        await filter.OnResourceExecutionAsync(firstResource, nextResource);
        await filter.OnActionExecutionAsync(first, nextAction);
        await filter.OnResourceExecutionAsync(secondResource, nextResource);

        Assert.Equal(1, resources);
        Assert.Equal(1, actions);
        Assert.Null(first.Result);
        Assert.Equal(StatusCodes.Status429TooManyRequests, Assert.IsType<RamshaActionResult>(secondResource.Result).StatusCode);
        Assert.True(int.TryParse(second.HttpContext.Response.Headers["Retry-After"], out var retry));
        Assert.True(retry > 0);
    }

    [Fact]
    public async Task Http_pipeline_rejects_malformed_requests_after_the_address_quota_before_model_binding()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(JwtAuthRateLimitHttpController).Assembly);
        builder.Services.Configure<JwtAuthRateLimitOptions>(options => options.LoginPermitLimit = 1);
        builder.Services.AddSingleton<JwtAuthRateLimiter>();
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var allowed = await client.PostAsJsonAsync("/jwt-rate-limit-test", new RamshaJwtAuthenticateRequest
        {
            UserName = "first", Password = "private"
        });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        using var rejected = await client.PostAsync("/jwt-rate-limit-test", new StringContent("{", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Contains("RateLimitExceeded", await rejected.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Rate_limit_logs_operation_and_partition_without_address_or_username()
    {
        var logger = new RecordingLogger<JwtAuthRateLimiter>();
        var options = Options.Create(new JwtAuthRateLimitOptions { LoginPermitLimit = 10, LoginPerUserPermitLimit = 1 });
        using var limiter = new JwtAuthRateLimiter(options, logger);
        var context = Context("192.0.2.75");
        await limiter.AcquireAsync(context, JwtAuthRateLimitOperation.Authenticate, "private-user");
        await limiter.AcquireAsync(context, JwtAuthRateLimitOperation.Authenticate, "private-user");
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(JwtAuthSecurityEvents.RateLimited, entry.Event);
        Assert.DoesNotContain("192.0.2.75", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("private-user", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Options_reject_invalid_permits_and_windows()
    {
        var options = new JwtAuthRateLimitOptions();
        options.Validate();
        options.LoginPermitLimit = 0;
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
        options.LoginPermitLimit = 1;
        options.RefreshWindow = TimeSpan.Zero;
        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
    }

    private static DefaultHttpContext Context(string address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        return context;
    }

    private static ActionExecutingContext ActionContext(IServiceProvider services, string username)
    {
        var http = Context("192.0.2.50");
        http.RequestServices = services;
        var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
        return new ActionExecutingContext(action, new List<IFilterMetadata>(),
            new Dictionary<string, object?> { ["request"] = new RamshaJwtAuthenticateRequest { UserName = username, Password = "not-logged" } }, new object());
    }
}

[ApiController]
[Route("jwt-rate-limit-test")]
public sealed class JwtAuthRateLimitHttpController : ControllerBase
{
    [HttpPost]
    [JwtAuthRateLimit(JwtAuthRateLimitOperation.Authenticate)]
    public IActionResult Authenticate([FromBody] RamshaJwtAuthenticateRequest request) => Ok();
}
