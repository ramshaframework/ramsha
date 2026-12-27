# Regression suite

## Organized Structure

The test suite is organized to mirror `src/`:

```text
tests/
├── Directory.Build.props                  # Shared test settings (xunit, Moq, net10.0)
├── Ramsha.TestKit/                        # Shared helpers (DirectoryQueryCounter, ModulePermissionTestPolicies, PermissionManagementTestServices, TestAuthentication, TestPermissionResolvers)
├── framework/
│   ├── Ramsha.Core.Tests/
│   ├── Ramsha.Caching.Tests/
│   ├── Ramsha.Common.Domain.Tests/
│   ├── Ramsha.Localization.Tests/
│   ├── Ramsha.LocalMessaging.Tests/
│   ├── Ramsha.UnitOfWork.Tests/
│   ├── Ramsha.EntityFrameworkCore.Tests/
│   ├── Ramsha.Files.Tests/
│   ├── Ramsha.Security.Tests/
│   ├── Ramsha.Settings.Tests/
│   └── Ramsha.AspNetCore.Tests/
├── modules/
│   ├── Ramsha.Identity.Tests/
│   ├── Ramsha.Jwt.Tests/
│   ├── Ramsha.Organization.Tests/
│   ├── Ramsha.Permissions.Tests/
│   ├── Ramsha.SettingsManagement.Tests/
│   ├── Ramsha.Translations.Tests/
│   └── Ramsha.Account.Tests/
└── integration/
    ├── Ramsha.Architecture.Tests/
    ├── Ramsha.CrossModule.Tests/
    └── Ramsha.Samples.Tests/
```

Run tests using the helper scripts in `tests/`:

**PowerShell (Windows / macOS / Linux):**

```powershell
./tests/run-tests.ps1                           # All test projects (Release)
./tests/run-tests.ps1 framework                 # Only tests/framework/*
./tests/run-tests.ps1 modules                   # Only tests/modules/*
./tests/run-tests.ps1 integration               # Only tests/integration/*
./tests/run-tests.ps1 Security                  # Projects matching *Security*
./tests/run-tests.ps1 all -Configuration Debug -Filter "Category!=Slow"
```

**Bash (Linux / macOS):**

```sh
./tests/run-tests.sh                            # All test projects (Release)
./tests/run-tests.sh framework                  # Only tests/framework/*
./tests/run-tests.sh modules                    # Only tests/modules/*
./tests/run-tests.sh integration                # Only tests/integration/*
./tests/run-tests.sh Security                   # Projects matching *Security*
./tests/run-tests.sh all Debug "FullyQualifiedName~Permission"
```

Or run an individual test project directly:

```sh
dotnet test tests/framework/Ramsha.Security.Tests/Ramsha.Security.Tests.csproj --configuration Release
```

The test project references the source projects (not published Ramsha packages).
Package versions are managed in `Directory.Packages.props`. Initial restore needs
access to NuGet.org. `.github/workflows/regression-tests.yml` runs this command on
Windows and Linux and uploads TRX results. A separate PostgreSQL 16 CI job runs
`PostgreSqlRefreshTokenTests`; to run them locally, set `RAMSHA_TEST_POSTGRES` to
a connection string for a disposable database and run:

```sh
dotnet test tests/modules/Ramsha.Jwt.Tests/Ramsha.Jwt.Tests.csproj --configuration Release --filter FullyQualifiedName~PostgreSqlRefreshTokenTests
```

The tests create and drop isolated schemas; the configured database user must be
allowed to create schemas. Without this variable the PostgreSQL tests are skipped.

Coverage:

- Core host registration: repeated sync/async calls reuse one engine, combine
  modules and preparation actions, and configure each module/dependency once.
- JWT refresh: reject missing, unknown, revoked, expired and replayed tokens;
  rotate active tokens once, keep independent login sessions, use current claims
  for the refresh owner, and return the replacement in both the cookie and body.
  Refresh also rejects locked, soft-deleted or currently ineligible owners without
  consuming their token, and allows retry after temporary lockout or confirmation.
  SQLite tests cover persistence, stale concurrent consumption, rollback, SHA-256
  storage, legacy migration and retention cleanup. Optional PostgreSQL tests cover
  concurrent stale rotation and rollback against a real provider. Rate-limit tests
  cover address and username partitions, HTTP 429/Retry-After and secret-free
  security logging. Configuration tests cover issuer/audience/key validation and bearer consistency.
- Identity store: token replacement/removal, claim lookup, cancellation and
  persistence across SQLite scopes; detached EF updates reconcile aggregate children.
  Role-store tests cover tracked/detached claim persistence, repository failures,
  cancellation and system-role protection.
- Local files: private/public round trips, overwrite protection, absolute paths,
  parent/sibling-prefix traversal, Unix case sensitivity and existing symlinks.
- Unit of work: stable IDs, draining events queued by handlers and subsequent
  saves, commit/callback ordering, handler/commit/callback failures, rollback and
  runaway event chains. Database/transaction collaborators here are test doubles.
- Permission definitions: group names on parents/children, expansion of unrestricted
  definitions to registered provider names, explicit restrictions, no-resolver
  configuration, and isolation of response lists from cached definitions.
- Bulk permission updates: mixed enable/disable, provider/key isolation,
  idempotence, full-batch validation, restricted providers, cancellation and error
  rollback; HTTP binding/model validation/authentication; real SQLite transaction
  commit/rollback using repository adapters and the unit-of-work implementation.
- Translations/localization: configured/legacy language initialization, default
  invariants and SQLite rollback, post-commit resource invalidation via real EF
  events, resource/culture precedence, file reload, live language-provider changes,
  and HTTP authorization of all mutation actions. See `docs/translations.md`.
- Translation paging: HTTP translation/language endpoints using the concrete EF
  repositories and SQLite (DTO projection, totals/header, empty/beyond-last pages),
  direct query, filtered/entity/projected/specification paging and read-only counts.
  Only the ambient UoW and context provider are fixed in these read-only tests.
- Notes sample: HTTP creation/read/audit, persistence across hosts, input
  validation, and 404s, using real local file storage and module registration.

Security compatibility note: `OldAccessToken` is retained in the JWT request DTO
but is no longer read to construct identity or roles. A valid refresh token is
sufficient; an expired, revoked or consumed one requires signing in again. Each
login and successful refresh returns a new refresh token; clients using the body
must retain it for their next request. The EF model stores SHA-256 digests in
`Token` and adds unique/cleanup indexes; hosts with existing JWT databases should
include them in their migration and resolve duplicate legacy values first. Custom
refresh-token repositories must implement atomic rotation and hash-aware lookup.

### Result serialization and error localization

`RamshaResultTests` covers self-reference-free JSON (including generic and
interface contracts), record formatting, error HTTP statuses, Code-based message
localization, explicit-message preservation, resource/culture selection, fallback
when the translation store fails, MVC error projection, success/paging compatibility,
and the exception handler. See [result configuration](../docs/results.md).

`BuiltInLocalizationTests` checks all `RamshaErrorsCodes` against embedded Arabic
and English JSON using the actual localization pipeline, plus regional fallback,
application resource inheritance/overrides, and default resource configuration.

`ResultLocalizationArgumentsTests` checks deferred localization arguments across
factories, records, field errors, generic conversions and exceptions, preserving
legacy overloads/deconstruction/deserialization and excluding arguments from JSON.
The real-pipeline tests in `BuiltInLocalizationTests` cover formatted Arabic/English
MVC and exception responses, culture-aware numbers, and malformed-template fallback.

### Read-only localization HTTP endpoints

`LocalizationEndpointTests` covers MVC localization endpoint access and enable/disable settings with JSON-only
resources, raw i18next dictionaries, inherited/regional values, authentication and
named policies, missing/unlisted resources, live provider changes and existing
translation-store overrides. See [localization API](../docs/localization-api.md).

The localization HTTP coverage also includes the separate application-configuration
bootstrap document, optional inline texts, authorized resource/base discovery,
exactly three canonical localization routes plus one app-config route,
removed legacy routes returning 404 without redirects,
module-owned client opt-in, private-resource and transitive-ancestor denial across
single/batch/bootstrap/dynamic reads, inherited policy enforcement, unchanged server reads,
batched loading without partial denial responses, resource count limits, current
request-culture selection, and canonical single/batch/configuration contracts.


Translations module integration coverage checks that a consumer module needs only
its dependency and DbContext replacement: default bootstrap/resource exposure,
controller discovery, language/store and editor-service registration. Editor tests
cover JSON/DB/inherited/regional merging, local override provenance, empty values,
key filtering and bounded paging. Administration reads and JSON-body writes share
the management policy; anonymous and ordinary users cannot access them.


ABP-style localization coverage includes database-independent MVC defaults,
configuration service contributors, dedicated own-text/base-resource bundles,
static/dynamic differences (including empty overrides), hidden-base filtering,
base/target editor comparisons and transactional restore with post-commit
invalidation/rollback. See docs/abp-localization-design.md for source references
and intentional contract differences.


Pre-login coverage verifies anonymous bootstrap, language configuration,
application-localization, single and batch resource reads without ERP option
configuration, even with a host fallback policy. Explicit sign-in/named-policy
restrictions and protected administration reads/writes remain covered.

### Settings

`SettingsTests` exercises definitions, value-presence semantics and U/G/C/M fallback,
JSON replacement and reset, SQLite/UoW persistence and rollback, provider checks,
self/cross-user management, secret encryption/redaction and explicit client projection.
See [settings integration and migration requirements](../docs/settings.md).

The dedicated `SettingsManagement.AspNetCore` integration owns the default encryption
adapter; tests ensure Domain/Persistence do not register it, API does not reference
the settings Domain, and the full consumer module still resolves it automatically.

### Setting options

`SettingOptionsTests.cs` (the shared SQLite Settings fixture) and
`SettingOptionValidationTests.cs` cover enum/manual Single/Multi choices, typed
JSON round trips, nullable/reset/empty semantics, duplicates, dynamic batch lookup,
DI source abstractions, target/item authorization, scope/culture isolation,
lazy/inline metadata, stale choices, HTTP paging/no-store and ordinary-setting
compatibility. `SettingOptionsDatabaseTests.cs` additionally exercises a real
SQLite warehouse catalog (scoped source, target filtering, off-page membership,
disable/delete changes). Setting overrides use the real SQLite store/UoW path.

### Identity service replacement

`IdentityServiceReplacementTests` covers the simple user/role facades, default
non-generic aliases, configured generic controllers over HTTP, customized DTOs,
entity types and keys, legacy compatibility, non-recursive base delegation, every
forwarded operation, scoped dependencies, and early configuration/init diagnostics.
It also checks that loading the Identity assembly does not require Identity
services in unrelated hosts. This is service-composition coverage, not a claim
that Identity's separate production-security hardening has been completed.

### Dynamic Identity policies

`IdentityPolicyTests.cs` uses the shared real SQLite Settings store/UoW fixture
with Identity's actual password/user validators, hashing, and lockout/sign-in logic.
It covers changed settings on an existing manager (create/add/change/reset password,
unique email/username, confirmation, lockout), global-only private definitions,
configuration/default/reset precedence, rejection before both manager/store writes,
nested/concurrent snapshot isolation, and module DI with replaced entity types.
See `docs/identity-settings.md` for policy names, defaults and extension behavior.
