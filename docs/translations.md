# Translations and localization reliability

## Minimal application integration

An application wrapper needs only a dependency and its DbContext registration:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Ramsha;
using Ramsha.Translations;
using Ramsha.Translations.Persistence;

public class AppTranslationsModule : RamshaModule
{
    public override void Register(RegisterContext context)
        => context.DependsOn<TranslationsModule>();

    public override void BuildServices(BuildServicesContext context)
        => context.Services.AddRamshaDbContext<AppTranslationsDbContext>(
            options => options.ReplaceDbContext<ITranslationsDbContext>());
}
```

`AppTranslationsDbContext` implements `ITranslationsDbContext` and calls
`builder.ConfigureTranslations()` in `OnModelCreating`. Configure the database
provider/connection and apply migrations through the application's normal database
setup. Resources are still defined once by their owning modules; the wrapper does
not re-register them. Keep the wrapper projects `Translations` and
`Translations.Contracts` with `AppTranslationsModule` and
`AppTranslationsContractsModule` as usual.

The dependency supplies language/provider/store registration, API discovery,
editor data, writes, and post-commit invalidation. Bootstrap and resource reads
are registered by the MVC dependency independently of Translations.
No host `TryAddTransient`, `AddApplicationPart`, duplicate UI resource controller,
merged-editor controller, or endpoint-options configuration is required.

### Default access

- `/api/configuration` and localization configuration are public by default so login
  pages can bootstrap languages before sign-in.
- Each owning module marks its client-safe resource definition once with
  `options.Resources.Add<MyResource>().ExposeToClient()`. Registration alone stays
  server-only. With no endpoint map, only these opted-in resources are discovered,
  for **anonymous and authenticated users**. No duplicate ERP list is needed.
  Client resources must contain only client-safe text, never secrets.
- A nonempty `RamshaLocalizationEndpointOptions.Resources` map replaces automatic
  discovery entirely. Use it when resources need separate policies or only a subset
  should be exposed; it cannot expose an unclassified definition. A child with any
  unclassified ancestor is also hidden (explicit reads return 404). Policies on
  listed client bases apply to children. A client-safe base omitted from the map
  may still contribute inherited values without being independently exposed.
- Every Translations/Languages administration action, including reads and editor
  data, requires `Ramsha.Translations.Manage`. The secure default requires the
  trusted `ramsha:translations:manage=true` claim. Public UI reads do not grant
  anonymous or ordinary signed-in users access to administration data.
- The module does not create an administrator, grant the management claim, or
  configure login for the application. Those remain normal identity concerns.

Hosts can optionally override options/policies after registering Ramsha, or disable
`RamshaApplicationConfigurationOptions.Enabled` and/or
`RamshaLocalizationEndpointOptions.Enabled`. The MVC module enables client reads even without Translations; resource reading
has no database dependency. Translations is responsible only for database-backed
languages/overrides and management.

## Built-in frontend/editor endpoints

| Purpose | Endpoint |
| --- | --- |
| Bootstrap, optionally with texts | `GET /api/configuration?culture=ar&includeLocalizationResources=true` |
| Raw i18next namespace | `GET /api/localization/resources/ar/App` |
| Resource batch | `GET /api/localization/resources?culture=ar&resourceNames=App&resourceNames=Inventory` |
| Registered resources for administration | `GET /api/translations/resources` |
| Translation database rows | `GET /api/translations` |
| Merged editor entries | `GET /api/translations/editor?resourceName=App&culture=ar&PageSize=50&PageNumber=1` |
| Save using a JSON body | `PUT /api/translations/entry` |

Use the application's actual resource names. Editor data is a paged array using
Ramsha's normal `PagedInfo` response header. `search` filters keys (case-insensitive),
`PageNumber` must be positive and `PageSize` is between 1 and 200. Each entry has:

```json
{
  "key": "common.save",
  "value": "حفظ",
  "jsonValue": "حفظ من JSON",
  "overrideValue": "حفظ",
  "hasOverride": true
}
```

`value` is the effective value with normal store ordering, inheritance and culture
fallback. `jsonValue` is the JSON-only baseline, including inherited/parent-culture
JSON and embedded defaults. `overrideValue` is a DB row belonging to exactly the
selected resource and culture: an inherited DB value is **not** mislabeled as a
local override. Empty overrides are valid (`hasOverride=true`); absent values are
null. These fields do not attempt full provenance across arbitrary custom stores.
Inactive but registered languages can be edited in preparation for activation.
Paging bounds the response, not loading of the merged dictionary in memory.

Save body:

```json
{
  "resourceName": "App",
  "culture": "ar",
  "key": "common.save",
  "value": "حفظ"
}
```

This calls the existing translation service/manager: it does not bypass validation,
transactions or post-commit cache invalidation. The original query-based
`PUT /api/translations` remains available. Saving an inherited key creates an
override on the selected resource; edit its owning resource unless that override
is intended. Aggregating resources such as AppHost should not be the default
editing target in the frontend.

The framework provides backend editor data, not a React administration screen.
Connect the existing editor to these APIs; refresh i18next resources after saves.
Raw templates/flat keys are preserved. No strict template validator, i18next shape
metadata, shortened cache TTL, browser push-sync, or request-culture-priority
change is required by this integration.

## Initialization and language lifecycle

On an empty database, initialization retains the neutral-culture catalog and
activates the languages configured in `RamshaLocalizationOptions.SupportedLanguages`
plus `DefaultLanguage`. Specific cultures such as `ar-YE` and `en-US` are included,
even though they are absent from the neutral catalog. The configured default is
active and default from the first request.

Existing databases are not reset to configuration on every restart. A valid
active default is preserved. Legacy missing/inactive/multiple defaults are
repaired to one active default (preferring an existing active default, then the
configured default). Unrelated disabled languages remain disabled.

Language mutations now use an independent, serializable transactional unit of
work. A default change validates the target before clearing previous flags.
Default languages cannot be deleted/deactivated: first choose another active
default. Culture names are validated/normalized using .NET `CultureInfo`.
`LanguageDto` includes `isActive` and `isDefault` for administration UIs.

Request-localization options are rebuilt from the current language provider on
each request, rather than cached indefinitely. This observes committed changes
from other processes as well, at the cost of reading the provider on each request
(the database provider currently performs two queries). Host configurators are
also invoked per request and should not retain or mutate shared request state.
If the provider is empty, configured languages/default are used instead of an
implicit framework `en-US` default.

## Resource and culture precedence

- Cultures are merged general-to-specific (`ar` before `ar-YE`).
- `includeParents: false` means exactly the requested culture; JSON stores no
  longer perform hidden fallback. The localizer requests the combined hierarchy.
- Invariant-culture loads use the configured default culture.
- Extended resources are ordered topologically, including diamonds. Later-listed
  bases override earlier bases; the requested resource overrides all its bases.
  Cycles and unknown extended resource names raise explicit configuration errors.
- Database query order does not determine resource precedence.
- Stores apply in configured order per culture (for example JSON followed by DB).
- `AddStore` adds unique names without recursion. Store names remain case-sensitive
  (`J` for JSON and `T` for database translations).
- Missing JSON directories are tolerated for database-only resources. For JSON
  hot reload, create resource directories before the initial load. File changes
  invalidate all configured resources sharing that directory, including inherited
  cache entries tagged with those resources.

## Transactions and cache invalidation

Translation writes own a transactional UoW and initialize new values before
adding an entity. Resource-tag invalidation is registered with
`IUnitOfWork.OnCompleted` and runs after commit, not during pre-commit domain-event
processing. Repeated events for one resource coalesce within that UoW. Client
cancellation is not used to cancel invalidation after a successful commit.

`IUnitOfWork` now exposes `OnCompleted(Func<Task>)`; custom implementations must
implement it with post-commit semantics. Child UoWs forward registration to their
parent. Post-commit callback failure cannot roll back an already committed write;
callers must not assume that any exception means the database is unchanged.
These changes close the pre-commit invalidation race, but do not provide a
transactional distributed-cache protocol or an outbox with durable retry. Use
an appropriate distributed cache and deployment strategy for multiple nodes.

## Protecting administration endpoints

Translation/language administration uses the operation permissions defined by
`TranslationsPermissionDefinitionProvider` in Translations.Contracts. Names live in
`TranslationsPermissions` in Translations.Shared. Every administration action declares
its exact `[Authorize(Policy = ...)]` requirement:

- Language reads: `translations:languages`; create/delete/activate/deactivate/set-default
  use the corresponding `:create`, `:delete`, `:activate`, `:deactivate`, `:setDefault` child.
- Resource, text and editor reads: `translations:texts`; save uses `:update`, restore uses `:restore`.

Authentication and an explicit grant are required. Parent/read grants do not grant writes.
Administrative permissions accept global U/R grants, not scoped organization grants.
The old management-claim policy was removed; issue real grants through the permission
management service. Public pre-login/frontend reads remain on `/api/localization` and do
not require administration grants or Translations persistence. Manual controller hosts
must activate Translations.Contracts and framework authorization rather than registering
an old claim policy.

## Existing database upgrade

The EF model now has a unique index on `Language.Culture`. Framework migrations
are owned by the consuming application: generate/review/apply a migration in its
DbContext/migrations project. Resolve any existing duplicate cultures before
applying the unique index; normalize legacy culture spellings consistently with
translation rows. No application-specific migration has been generated here.
Serializable/rollback guarantees require a transactional database provider.
These managers intentionally commit independently of any outer UoW.

## Regression tests

The suite includes JSON/fallback/inheritance tests, SQLite language lifecycle,
initialization/legacy repair and rollback tests, real EF domain-event extraction
with post-commit invalidation tests, request language-refresh tests, and HTTP
401/403/200 checks for every mutation action. SQLite tests use test repository
adapters, not the complete production repository-registration pipeline.

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --configuration Release
```

## Built-in framework error resource

`Ramsha.Localization` registers `RamshaResource` (`Ramsha`) and selects it as the
default error-message resource. Its Arabic/English JSON is embedded in the assembly
and covers all `RamshaErrorsCodes`. Use
`options.Resources.Add<AppResource>().Extend<RamshaResource>().SetPath("App")`
and select `typeof(AppResource)` in `RamshaErrorLocalizationOptions.ResourceType`
to inherit those defaults and override individual keys. This is resource-definition
inheritance, not C# class inheritance. See [results](results.md) for full setup.

## Browser-facing localization reads

Read-only `/api/localization` and its `/resources` batch/single endpoints are features of
`Ramsha.AspNetCore.Mvc`, not the Translations API. They work with JSON-only
localization and automatically use the registered database language provider/store
when Translations is enabled. UI resource reads are public by default;
an explicit resource map and `AllowAnonymous=false` or a named policy can restrict
access when needed. Management reads/writes remain protected. See [configuration and i18next usage](localization-api.md).

Browser bootstrap settings are served by the separate
`/api/configuration` controller under a `localization` section. Clients
can discover authorized resources, include texts, or load several resources through
`GET /api/localization/resources`. Language metadata is read from the bootstrap
`localization` section. Legacy `/api/app-localization/*`, `/api/app-localization`, `/api/app-config`,
`/api/localization/config` and `/api/application-configuration` routes are removed, with no compatibility aliases. See [bootstrap and batch configuration](localization-api.md).

## ABP-style language text comparison and restore

The management implementation follows ABP's published Language Management behavior,
not its private Pro source. See [source review and differences](abp-localization-design.md).

```http
GET /api/translations/editor?resourceName=App&baseCulture=en&culture=ar&onlyEmpty=true&search=save&PageSize=50&PageNumber=1
```

With `baseCulture`, entries contain `key`, `baseValue`, `value`, and `hasOverride`.
The base value uses normal resource/culture fallback. The target `value` is strictly
for the selected resource/culture, so inherited/parent text does not incorrectly
mark a translation as finished. `search` matches keys or base/target values;
`onlyEmpty` includes null and empty target values. Both cultures must exist, but
can be inactive. Omitting `baseCulture` preserves the original merged/JSON/override
editor response. `onlyEmpty` requires comparison mode.

Restore the selected DB override using:

```http
DELETE /api/translations/entry?resourceName=App&culture=ar&key=common.save
```

Restore is idempotent, transactional, and invalidates resource caches after commit.
It does not edit JSON or delete a base resource's translation. The normal loader
then supplies the default/inherited value. The browser must reload the full affected
resource after a restore; a dynamic-only delta cannot erase stale client values.
The same management policy protects comparison, save, and restore.
