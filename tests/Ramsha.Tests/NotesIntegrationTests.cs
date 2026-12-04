using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Files;
using Ramsha.Notes;

namespace Ramsha.Tests;

public sealed class NotesIntegrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ramsha-notes-" + Guid.NewGuid());
    private readonly WebApplicationFactory<Program> _factory;

    public NotesIntegrationTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.PostConfigure<RamshaFilesOptions>(options =>
            {
                options.RootFilesPath = Path.Combine(_root, "private");
                options.PublicRootFilesPath = Path.Combine(_root, "public");
            })));
    }

    [Fact]
    public async Task Create_read_audit_and_restart_round_trip()
    {
        using var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/notes", new CreateNote("مرحبا Ramsha"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var receipt = (await response.Content.ReadFromJsonAsync<NoteReceipt>())!;
        Assert.NotEqual(Guid.Empty, receipt.Id);
        Assert.NotEqual(Guid.Empty, receipt.UnitOfWorkId);
        Assert.True(receipt.Completed);
        Assert.Equal(new[] { "NoteCreated", "AuditWritten" }, receipt.Events);
        Assert.Equal($"/notes/{receipt.Id}", response.Headers.Location!.ToString());
        Assert.Equal("مرحبا Ramsha", await client.GetStringAsync(response.Headers.Location));
        Assert.Contains(receipt.Id.ToString(), await client.GetStringAsync($"/notes/{receipt.Id}/audit"));

        // A separate application host uses the same files; persistence is not an in-memory stub.
        using var restarted = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.PostConfigure<RamshaFilesOptions>(options =>
                options.RootFilesPath = Path.Combine(_root, "private"))));
        using var restartedClient = restarted.CreateClient();
        Assert.Equal("مرحبا Ramsha", await restartedClient.GetStringAsync($"/notes/{receipt.Id}"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_note_is_rejected(string text)
    {
        using var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/notes", new CreateNote(text));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(Directory.Exists(Path.Combine(_root, "private", "notes")));
    }

    [Fact]
    public async Task Oversized_note_is_rejected_and_unknown_note_returns_404()
    {
        using var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/notes", new CreateNote(new string('x', 4097)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var missing = await client.GetAsync($"/notes/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }
}
