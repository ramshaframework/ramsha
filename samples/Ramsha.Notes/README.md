# Ramsha Notes — small integration sample

Requires **.NET SDK 10.0**. No database, Redis, secrets or external service is needed.
Run from the repository root:

```sh
dotnet run --project samples/Ramsha.Notes --urls http://0.0.0.0:5080
```

Open the server URL for endpoint instructions. For a local terminal:

```sh
curl -i http://localhost:5080/notes \
  -H 'Content-Type: application/json' -d '{"text":"Hello Ramsha"}'
# Use the returned Location header:
curl http://localhost:5080/notes/<id>
curl http://localhost:5080/notes/<id>/audit
```

The sample uses `AddRamsha`, a `NotesModule` depending on `FilesModule` and
`UnitOfWorkModule`, the real local file store, and a request-scoped event bus.
Creating a note publishes `NoteCreated`; its handler stores an audit file and
queues `AuditWritten`. Both event batches finish before `OnCompleted` runs.
The response includes the stable unit-of-work ID and handled events.

Data is stored under `App_Data/private`, outside the web root, and survives
restarts. Override its location using `Notes__RootPath` (an absolute path is
recommended). Read endpoints accept GUIDs, not arbitrary filesystem paths.

## Tests

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --configuration Release
```

The tests cover JWT identity/roles and token expiration, storage traversal and
symlinks, event chains and completion callbacks, and actual HTTP requests to this
sample using `WebApplicationFactory`. Test data lives in isolated temporary
folders. CI runs the suite on Linux and Windows; symlink creation and Unix case
sensitivity tests run only on Linux.

## Deliberate limits

This is a **local learning/integration sample**, not a production notes service:
there is no authentication, authorization, rate limiting or transactional file
rollback. A failed audit write does not undo the already-written note. Do not
expose it publicly with real data. General unit-of-work tests use test doubles. The permission bulk-update and translation tests
separately exercise commit/rollback against in-memory SQLite.

Local storage rejects lexical path escapes and existing symlinks/junctions
within the configured tree. Keep the storage tree and its parent directories
writable only by trusted processes: path validation is not an OS-level sandbox
against concurrent symlink replacement.
