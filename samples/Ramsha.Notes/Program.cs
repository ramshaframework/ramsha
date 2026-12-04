using System.Text;
using Ramsha;
using Ramsha.Files;
using Ramsha.Notes;
using Ramsha.UnitOfWork;
using Ramsha.UnitOfWork.Abstractions;

var builder = WebApplication.CreateBuilder(args);
var ramsha = builder.Services.AddRamsha(r => r.AddModule<NotesModule>());
builder.Services.Configure<RamshaFilesOptions>(options =>
{
    var root = builder.Configuration["Notes:RootPath"]
        ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data");
    options.RootFilesPath = Path.Combine(root, "private");
    options.PublicRootFilesPath = Path.Combine(root, "public");
});

var app = builder.Build();
await ramsha.Initialize(app.Services);

app.MapGet("/", () => Results.Ok(new
{
    sample = "Ramsha Notes",
    create = "POST /notes with JSON {\"text\":\"Hello Ramsha\"}",
    read = "GET /notes/{id}",
    audit = "GET /notes/{id}/audit",
    warning = "Local learning sample only: no authentication or transactional file rollback."
}));

app.MapPost("/notes", async (CreateNote request, IFileHandler files,
    UnitOfWork uow, NotesEventBus events, CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 4096)
        return Results.BadRequest(new { error = "Text must contain 1 to 4096 characters." });

    var id = Guid.NewGuid();
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(request.Text));
    var result = await files.SaveAsync(stream, new($"{id}.txt", "notes"), cancellationToken);
    if (!result.Succeeded)
        return Results.Problem("Could not save note.");

    uow.Initialize(new UnitOfWorkOptions());
    var completed = false;
    uow.OnCompleted(() => { completed = true; return Task.CompletedTask; });
    uow.EnqueueLocalEvent(new(new NoteCreated(id)));
    await uow.CompleteAsync(cancellationToken);

    return Results.Created($"/notes/{id}", new NoteReceipt(id, uow.Id, completed, events.Handled.ToArray()));
});

app.MapGet("/notes/{id:guid}", (Guid id, IFileHandler files, CancellationToken ct)
    => ReadFile(files, new($"notes/{id}.txt", false), ct));
app.MapGet("/notes/{id:guid}/audit", (Guid id, IFileHandler files, CancellationToken ct)
    => ReadFile(files, new($"audit/{id}.txt", false), ct));

app.Run();

static async Task<IResult> ReadFile(IFileHandler files, RamshaFileInfo info, CancellationToken ct)
{
    await using var stream = await files.GetAsync(info, ct);
    if (stream is null) return Results.NotFound();
    using var reader = new StreamReader(stream);
    return Results.Text(await reader.ReadToEndAsync(ct));
}

// Public entry point for WebApplicationFactory integration tests.
public partial class Program { }
