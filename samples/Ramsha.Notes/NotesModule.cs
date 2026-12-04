using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Ramsha.Files;
using Ramsha.UnitOfWork;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Notes;

public class NotesModule : RamshaModule
{
    public override void Register(RegisterContext context)
    {
        context.DependsOn<FilesModule>().DependsOn<UnitOfWorkModule>();
    }

    public override void BuildServices(BuildServicesContext context)
    {
        context.Services.AddScoped<NotesEventBus>();
        context.Services.AddScoped<IUnitOfWorkLocalEventBus>(sp => sp.GetRequiredService<NotesEventBus>());
    }
}

public record CreateNote(string Text);
public record NoteReceipt(Guid Id, Guid UnitOfWorkId, bool Completed, string[] Events);
public record NoteCreated(Guid Id);
public record AuditWritten(Guid Id);

public class NotesEventBus(IFileHandler files, UnitOfWork.UnitOfWork uow) : IUnitOfWorkLocalEventBus
{
    public List<string> Handled { get; } = [];

    public async Task Publish(UoWLocalEvent ev, CancellationToken cancellationToken = default)
    {
        switch (ev.Data)
        {
            case NoteCreated note:
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes($"Created note {note.Id}")))
                {
                    var result = await files.SaveAsync(stream, new($"{note.Id}.txt", "audit"), cancellationToken);
                    if (!result.Succeeded) throw new IOException("Could not write audit record.");
                }
                Handled.Add(nameof(NoteCreated));
                // This second event is enqueued while publishing the first batch.
                uow.EnqueueLocalEvent(new(new AuditWritten(note.Id)));
                break;
            case AuditWritten:
                Handled.Add(nameof(AuditWritten));
                break;
        }
    }

    public async Task PublishMany(IEnumerable<UoWLocalEvent> events, CancellationToken cancellationToken = default)
    {
        foreach (var ev in events) await Publish(ev, cancellationToken);
    }
}
