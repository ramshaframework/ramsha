using System.Data.Common;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Ramsha.AspNetCore;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.Organization.AspNetCore;
using Ramsha.UnitOfWork;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed class RequestUnitOfWorkTests
{
    [Fact]
    public void Standard_pipeline_selects_metadata_before_unit_and_initializes_before_auth_and_organization()
    {
        using var services = new ServiceCollection().AddOptions()
            .AddSingleton<OrganizationHttpEnabled>().BuildServiceProvider();
        var pipeline = new RamshaAppPipeline<IApplicationBuilder>();
        var context = new RamshaPipelineContext(pipeline, services);
        new AspNetCorePipelineContributor().Configure(context);
        new OrganizationPipelineContributor().Configure(context);
        var names = pipeline.GetEntries().Select(e => e.Name).ToList();
        Assert.True(names.IndexOf(AspNetCorePipelineEntries.ExceptionHandler) < names.IndexOf(AspNetCorePipelineEntries.UnitOfWork));
        Assert.True(names.IndexOf(AspNetCorePipelineEntries.Routing) < names.IndexOf(AspNetCorePipelineEntries.UnitOfWork));
        Assert.True(names.IndexOf(AspNetCorePipelineEntries.UnitOfWork) < names.IndexOf(AspNetCorePipelineEntries.Authentication));
        Assert.True(names.IndexOf(AspNetCorePipelineEntries.UnitOfWork) < names.IndexOf("ramsha_organization_context"));
        Assert.True(names.IndexOf("ramsha_organization_context") < names.IndexOf(AspNetCorePipelineEntries.Authorization));
    }

    [Fact]
    public async Task Deferred_save_and_local_event_writes_keep_validated_organization_until_commit()
    {
        using var f = new Fixture();
        using var response = await f.Send("/write");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("success", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, f.State.Commits); Assert.Equal(1, f.State.Callbacks);
        var rows = await f.ReadRows();
        Assert.Equal(new[] { "action", "event" }, rows.Select(r => r.Text).OrderBy(x => x));
        Assert.All(rows, row => { Assert.Equal(f.Company, row.CompanyId); Assert.Equal(f.Branch, row.BranchId); });
        Assert.Null(f.Current.CompanyId); Assert.Null(f.Current.BranchId);
        Assert.True(f.State.EarlyTransactional); Assert.True(f.State.EarlyRead);
    }

    [Theory]
    [InlineData("save")]
    [InlineData("event")]
    [InlineData("commit")]
    public async Task Failures_never_publish_buffered_success_headers_or_body_and_rollback(string failure)
    {
        using var f = new Fixture(); f.State.Failure = failure;
        using var response = await f.Send("/write");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("failed", await response.Content.ReadAsStringAsync());
        Assert.False(response.Headers.Contains("X-Success"));
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Callbacks);
        Assert.Null(f.Current.CompanyId); Assert.Null(f.Current.BranchId);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(403)]
    [InlineData(500)]
    public async Task Error_status_rolls_back_already_flushed_changes_without_running_completion(int status)
    {
        using var f = new Fixture();
        using var response = await f.Send("/reject/" + status);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("rejected", await response.Content.ReadAsStringAsync());
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Commits); Assert.Equal(0, f.State.Callbacks);
    }

    [Fact]
    public async Task OnStarting_error_status_is_checked_before_commit()
    {
        using var f = new Fixture();
        using var response = await f.Send("/starting-error");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Commits);
    }

    [Fact]
    public async Task Explicit_start_complete_and_body_writer_do_not_publish_before_commit()
    {
        using var f = new Fixture(); f.State.Failure = "commit";
        using var response = await f.Send("/explicit-start");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("failed", await response.Content.ReadAsStringAsync());
        Assert.Empty(await f.ReadRows());
    }

    [Fact]
    public async Task Response_limit_is_fail_closed_even_if_application_catches_the_overflow()
    {
        using var f = new Fixture();
        using var response = await f.Send("/overflow");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Commits);
    }

    [Theory]
    [InlineData("/send-file")]
    [InlineData("/disable-buffering")]
    public async Task Alternative_response_features_cannot_bypass_commit_safety(string path)
    {
        using var f = new Fixture(); f.State.Failure = "commit";
        using var response = await f.Send(path);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("failed", await response.Content.ReadAsStringAsync());
        Assert.Empty(await f.ReadRows());
    }

    [Fact]
    public async Task Default_reads_and_explicit_readonly_POST_do_not_start_transactions()
    {
        using var f = new Fixture();
        using var read = await f.Send("/read", HttpMethod.Get);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode); Assert.False(f.State.EarlyTransactional);
        using var post = await f.Send("/read-post");
        Assert.Equal(HttpStatusCode.OK, post.StatusCode); Assert.False(f.State.EarlyTransactional);
        Assert.Equal(0, f.State.Commits);
    }

    [Fact]
    public async Task Invalid_organization_never_runs_action_or_commits_early_reads()
    {
        using var f = new Fixture(); f.State.DenyAccess = true;
        using var response = await f.Send("/write");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Commits);
    }

    [Fact]
    public async Task Unsupported_requested_transaction_fails_instead_of_silently_saving_without_it()
    {
        using var f = new Fixture(); f.State.Failure = "begin";
        using var response = await f.Send("/transaction-required");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Commits);
    }

    [Fact]
    public async Task Cancellation_before_completion_rolls_back_flushed_changes()
    {
        using var f = new Fixture();
        using var response = await f.Send("/cancel");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Commits);
    }

    [Fact]
    public async Task Callback_failure_after_commit_is_not_rolled_back_or_retried()
    {
        using var f = new Fixture(); f.State.Failure = "callback";
        using var response = await f.Send("/write");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(2, (await f.ReadRows()).Count); Assert.Equal(1, f.State.Commits);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public void Write_defaults_require_atomic_transactions_and_buffered_responses(string method)
    {
        var http = new DefaultHttpContext(); http.Request.Method = method;
        Assert.Equal(new RequestUnitOfWorkPolicy(true, true, true), new RamshaRequestUnitOfWorkOptions().GetPolicy(http));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public void Read_defaults_do_not_buffer_or_require_transactions(string method)
    {
        var http = new DefaultHttpContext(); http.Request.Method = method;
        var options = new RamshaRequestUnitOfWorkOptions();
        Assert.Equal(new RequestUnitOfWorkPolicy(false, false, false), options.GetPolicy(http));
        options.SelectPolicy = _ => new(true, true, true);
        Assert.Equal(new RequestUnitOfWorkPolicy(true, true, true), options.GetPolicy(http));
    }

    [Fact]
    public async Task Manual_rollback_cannot_be_misreported_as_success()
    {
        using var f = new Fixture();
        using var response = await f.Send("/manual-rollback");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(await f.ReadRows()); Assert.Equal(0, f.State.Commits);
    }

    [Fact]
    public async Task Success_with_completed_body_writer_is_committed_once()
    {
        using var f = new Fixture();
        using var response = await f.Send("/explicit-start");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("success", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, f.State.Commits); Assert.Equal(2, (await f.ReadRows()).Count);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly TestServer server;
        public State State { get; } = new();
        public CurrentOrganization Current { get; } = new();
        public Guid Company { get; } = Guid.NewGuid();
        public Guid Branch { get; } = Guid.NewGuid();
        private readonly Guid user = Guid.NewGuid();
        private readonly SaveFailure saves;
        private readonly CommitFailure commits;

        public Fixture()
        {
            connection.Open(); saves = new(State); commits = new(State);
            using (var setup = NewDb()) setup.Database.EnsureCreated();
            var access = new Mock<IOrganizationScopeAccessValidator>();
            access.Setup(a => a.HasScopeAccessAsync(user, Company, Branch, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => !State.DenyAccess);
            var connections = new Mock<IConnectionStringResolver>();
            connections.Setup(c => c.ResolveAsync(It.IsAny<string>())).ReturnsAsync("Data Source=:memory:");
            var types = new Mock<IEfDbContextTypeProvider>(); types.Setup(t => t.GetDbContextType(typeof(TestDb))).Returns(typeof(TestDb));
            server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
            {
                services.AddRouting(); services.AddLogging(); services.AddAuthorization();
                services.Configure<RamshaRequestUnitOfWorkOptions>(o => o.MaxBufferedResponseBytes = 4096);
                services.AddSingleton<ICurrentUnitOfWork, CurrentUnitOfWork>();
                services.AddScoped<IUnitOfWorkManager, UnitOfWorkManager>();
                services.AddScoped<Ramsha.UnitOfWork.UnitOfWork>();
                services.AddSingleton<ICurrentOrganization>(Current).AddSingleton(access.Object);
                services.AddSingleton(connections.Object).AddSingleton(types.Object);
                services.AddScoped<TestDb>(_ => NewDb());
                services.AddScoped<IDbContextProvider<TestDb>, UoWDbContextProvider<TestDb>>();
                services.AddScoped<IUnitOfWorkLocalEventBus, EventBus>();
                services.AddSingleton(State);
            }).Configure(app =>
            {
                app.Use(async (http, next) =>
                {
                    try { await next(); }
                    catch
                    {
                        Assert.False(http.Response.HasStarted);
                        http.Response.Clear(); http.Response.StatusCode = 500;
                        await http.Response.WriteAsync("failed");
                    }
                });
                app.UseRouting(); app.UseUnitOfWork();
                // Simulate authentication/access reads BEFORE organization is selected.
                app.Use(async (http, next) =>
                {
                    var work = http.RequestServices.GetRequiredService<IUnitOfWorkManager>().Current!;
                    State.EarlyTransactional = work.Options.IsTransactional;
                    var db = await http.RequestServices.GetRequiredService<IDbContextProvider<TestDb>>().GetDbContextAsync();
                    await db.Rows.CountAsync(); State.EarlyRead = true;
                    http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], "test"));
                    await next();
                });
                app.UseMiddleware<OrganizationContextMiddleware>();
                app.UseEndpoints(endpoints =>
                {
                    async Task Write(HttpContext http)
                    {
                        var work = http.RequestServices.GetRequiredService<IUnitOfWorkManager>().Current!;
                        var db = await http.RequestServices.GetRequiredService<IDbContextProvider<TestDb>>().GetDbContextAsync();
                        db.Rows.Add(new OwnedRow { Text = "action" });
                        work.OnCompleted(() =>
                        {
                            Assert.Equal(Company, Current.CompanyId); Assert.Equal(Branch, Current.BranchId);
                            State.Callbacks++;
                            if (State.Failure == "callback") throw new InvalidOperationException("callback");
                            return Task.CompletedTask;
                        });
                        work.EnqueueLocalEvent(new("created"));
                        http.Response.Headers["X-Success"] = "true";
                    }
                    var organization = new OrganizationContextAttribute(OrganizationContextRequirement.Branch);
                    endpoints.MapPost("/write", async http => { await Write(http); await http.Response.WriteAsync("success"); }).WithMetadata(organization);
                    endpoints.MapPost("/reject/{status}", async http =>
                    {
                        await Write(http);
                        await http.RequestServices.GetRequiredService<IUnitOfWorkManager>().Current!.SaveChangesAsync();
                        http.Response.StatusCode = int.Parse((string)http.Request.RouteValues["status"]!);
                        await http.Response.WriteAsync("rejected");
                    }).WithMetadata(organization);
                    endpoints.MapPost("/manual-rollback", async http =>
                    {
                        await Write(http);
                        await http.RequestServices.GetRequiredService<IUnitOfWorkManager>().Current!.RollbackAsync();
                        await http.Response.WriteAsync("success");
                    }).WithMetadata(organization);
                    endpoints.MapPost("/starting-error", async http =>
                    {
                        await Write(http);
                        http.Response.OnStarting(() => { http.Response.StatusCode = 400; return Task.CompletedTask; });
                    }).WithMetadata(organization);
                    endpoints.MapPost("/explicit-start", async http =>
                    {
                        await Write(http);
                        await http.Response.StartAsync();
                        await http.Response.BodyWriter.WriteAsync("success"u8.ToArray());
                        await http.Response.BodyWriter.CompleteAsync();
                        await http.Response.CompleteAsync();
                    }).WithMetadata(organization);
                    endpoints.MapPost("/send-file", async http =>
                    {
                        await Write(http);
                        var file = Path.GetTempFileName();
                        try
                        {
                            await File.WriteAllTextAsync(file, "success");
                            await http.Features.Get<IHttpResponseBodyFeature>()!.SendFileAsync(file, 0, null, http.RequestAborted);
                        }
                        finally { File.Delete(file); }
                    }).WithMetadata(organization);
                    endpoints.MapPost("/disable-buffering", async http =>
                    {
                        await Write(http);
                        http.Features.Get<IHttpResponseBodyFeature>()!.DisableBuffering();
                    }).WithMetadata(organization);
                    endpoints.MapPost("/overflow", async http =>
                    {
                        await Write(http);
                        try { await http.Response.Body.WriteAsync(new byte[4097]); }
                        catch (InvalidOperationException) { }
                    }).WithMetadata(organization);
                    endpoints.MapPost("/cancel", async http =>
                    {
                        await Write(http);
                        await http.RequestServices.GetRequiredService<IUnitOfWorkManager>().Current!.SaveChangesAsync();
                        http.RequestAborted = new CancellationToken(canceled: true);
                    }).WithMetadata(organization);
                    endpoints.MapPost("/transaction-required", async http => { await Write(http); })
                        .WithMetadata(organization, new RequestUnitOfWorkAttribute { RequireAtomicTransaction = false });
                    endpoints.MapGet("/read", http => http.Response.WriteAsync("read"));
                    endpoints.MapPost("/read-post", http => http.Response.WriteAsync("read"))
                        .WithMetadata(new RequestUnitOfWorkAttribute { IsTransactional = false, BufferResponse = false, RequireAtomicTransaction = false });
                });
            }));
        }

        private TestDb NewDb() => new(new DbContextOptionsBuilder<TestDb>().UseSqlite(connection)
            .AddInterceptors(new CompanyOwnedInterceptor(Current, Options.Create(new OrganizationDataOptions { Enabled = true })),
                new BranchOwnedInterceptor(Current, Options.Create(new OrganizationDataOptions { Enabled = true })), saves, commits).Options);
        public async Task<HttpResponseMessage> Send(string path, HttpMethod? method = null)
        {
            using var client = server.CreateClient();
            using var request = new HttpRequestMessage(method ?? HttpMethod.Post, path);
            request.Headers.Add("X-Company-Id", Company.ToString()); request.Headers.Add("X-Branch-Id", Branch.ToString());
            return await client.SendAsync(request);
        }
        public async Task<List<OwnedRow>> ReadRows()
        {
            using var db = NewDb(); return await db.Rows.AsNoTracking().ToListAsync();
        }
        public void Dispose() { server.Dispose(); connection.Dispose(); }
    }

    public sealed class State
    {
        public string? Failure;
        public int Commits, Callbacks;
        public bool EarlyTransactional, EarlyRead, DenyAccess;
    }
    private sealed class EventBus(IDbContextProvider<TestDb> contexts, State state) : IUnitOfWorkLocalEventBus
    {
        public async Task Publish(UoWLocalEvent @event, CancellationToken cancellationToken = default)
        {
            if (state.Failure == "event") throw new InvalidOperationException("event");
            var db = await contexts.GetDbContextAsync(); db.Rows.Add(new OwnedRow { Text = "event" });
        }
        public async Task PublishMany(IEnumerable<UoWLocalEvent> events, CancellationToken cancellationToken = default)
        { foreach (var @event in events) await Publish(@event, cancellationToken); }
    }
    private sealed class SaveFailure(State state) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
            => state.Failure == "save" ? throw new InvalidOperationException("save") : ValueTask.FromResult(result);
    }
    private sealed class CommitFailure(State state) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(DbConnection connection,
            TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
            => state.Failure == "begin" ? throw new NotSupportedException("begin") : ValueTask.FromResult(result);

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (state.Failure == "commit") throw new InvalidOperationException("commit");
            state.Commits++; return ValueTask.FromResult(result);
        }
    }
    public sealed class TestDb(DbContextOptions<TestDb> options) : DbContext(options), IEFDbContext
    { public DbSet<OwnedRow> Rows => Set<OwnedRow>(); }
    public sealed class OwnedRow : ICompanyOwned, IBranchOwned
    {
        public int Id { get; set; }
        public string Text { get; set; } = "";
        public Guid? CompanyId { get; set; }
        public Guid? BranchId { get; set; }
    }
}
