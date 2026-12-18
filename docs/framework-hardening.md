# Framework hardening: DI, permissions, cache, files and rollback diagnostics

## Dependency injection ownership

`BuildRamshaServiceProvider` / `UseRamshaServiceProvider` now retain the actual
Microsoft DI root rather than replacing it with an undisposed hidden scope.
The wrapper implements `IDisposable` and `IAsyncDisposable`; dispose the root you
build manually (the host owns its provider when using the host factory).

Explicit scopes created through the Ramsha provider share the root's singletons,
keep scope-local services separate and dispose their underlying scope once. Async
scope disposal supports async-only disposable services. Root scoped resolutions
now correctly fail under the default `ValidateScopes=true`; callers that previously
relied on the hidden root scope must explicitly create a scope.

Service detection delegates to native DI, including closed generics, enumerables
and keyed registrations. Hooks/resolvers are retained for explicit resolutions
through wrapped child scopes. Constructor injection inside Microsoft DI still
follows native DI semantics; this is not interception of every internal dependency
construction. Resolver-created instances retain their resolver's ownership contract.

`IServiceProviderHook` has an additive default overload accepting the resolving
provider. Existing hooks continue to work. PropertyInitializer uses that provider
for injectable properties and preserves non-null values. Singleton property
injection uses the root, so it cannot silently capture a child-scoped dependency.
Register hooks/resolvers with lifetimes suitable for where they are used; root
resolution cannot depend on scoped hooks/resolvers.

## Permission checks

- The no-principal `IsAssignedAsync(name)` overload uses the injected
  `IPrincipalAccessor`; with no accessor/principal it denies, not throws.
- Checker and U resolver use `FindAuthenticatedUserId`, reading only authenticated
  identities and the configured `RamshaClaimsTypes.UserId`.
- Missing or conflicting authenticated user IDs deny access. Duplicate matching
  identifiers are accepted; unauthenticated identities cannot shadow an ID.
- Permission providers invoked by the checker receive only authenticated identities.
  Provider eligibility and deny-overrides-allow behavior remain unchanged.
- AuthorizationHandler accepts authenticated secondary identities too, while still
  requiring authentication. Original two-argument checker construction remains.

This tightens direct checker calls, not just HTTP authorization. Applications must
not construct a trusted authenticated identity from unverified client claims.

## Cache tags

`RamshaCache.SetAsync` now forwards its `tags` argument to HybridCache, matching
GetOrCreateAsync. RemoveByTagAsync therefore invalidates either write path.
Untagged calls and expiration/cancellation options retain their behavior.

## Safe local file publication

Uploads are written to a random temporary file in the destination directory,
flushed, closed and then moved into place. A failed/cancelled copy does not truncate
an existing destination or publish a partial new file. Non-overwrite publication
uses the filesystem's no-overwrite move, including concurrent-destination races.
Temporary files are cleaned in finally; cleanup failures are logged.

The destination is revalidated before publication. Existing traversal/symlink
checks remain, and the storage tree must still be writable only by trusted local
processes: checks do not eliminate filesystem TOCTOU races. Same-directory rename
is not a distributed transaction, power-loss durability guarantee, or rollback
participation with a database transaction. Abrupt process termination may leave
an orphaned staging file requiring operational cleanup.

Delete failures are logged internally and returned as a generic internal-error
result. Exception messages, physical paths and internal exception details are
not inserted into the result's code/message. Existing direct-construction APIs
remain available; ILogger is optional for manually constructed storage instances.

## Rollback diagnostics

Each failed database/transaction rollback logs the original exception, participant
type and UnitOfWork Id. No participant dictionary keys/connection strings are
explicitly added to the structured message. Remaining participants are still
attempted, and rollback errors do not replace the original operation exception.

`IsRolledBack` means rollback was requested/attempted, not proof that every participant
succeeded. Failure logs explicitly mark the outcome as potentially uncertain.
Logging and alerting access must be restricted; driver exceptions can contain
sensitive operational details.

## Regression tests

- FrameworkServiceProviderTests: scope isolation, root/scoped sync+async disposal,
  hooks/resolvers, singleton property safety, keyed/generic service detection.
- FrameworkPermissionCheckerTests: ambient and direct API, anonymous and conflicting
  identities, custom claim mapping, provider filtering and deny precedence.
- FrameworkCacheTests: real HybridCache tag invalidation for both write paths.
- LocalFileStorageTests: failed/cancelled overwrite, partial new upload cleanup,
  successful replacement, no-overwrite publication race and generic delete errors.
- FrameworkRollbackDiagnosticsTests: all rollback participants attempted, logged
  failures with UoW Id, original exception preserved.

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter 'FullyQualifiedName~FrameworkServiceProviderTests|FullyQualifiedName~FrameworkPermissionCheckerTests|FullyQualifiedName~FrameworkCacheTests|FullyQualifiedName~LocalFileStorageTests|FullyQualifiedName~FrameworkRollbackDiagnosticsTests'
```

No .NET SDK is available in the editing environment. Tests are added but have not
been compiled/executed here; C# syntax parsing and git diff checks are not a test run.
