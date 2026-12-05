# Translations and localization reliability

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

All translation/language write actions require the named policy
`Ramsha.Translations.Manage`. The module supplies a secure default requiring an
authenticated principal with trusted claim `ramsha:translations:manage = true`.
It does not assume an administrator role name. Read actions remain unchanged.
Only issue the claim through trusted server-side identity administration.

Hosts may replace the policy, for example after registering Ramsha:

```csharp
using Microsoft.AspNetCore.Authorization;
using Ramsha.Translations.Api;

builder.Services.PostConfigure<AuthorizationOptions>(options =>
    options.AddPolicy(TranslationsAuthorizationPolicies.Manage, policy =>
        policy.RequireAuthenticatedUser().RequireRole("YourAdministratorRole")));
```

If controllers are registered manually without `TranslationsApiModule`, also
register the policy with
`services.AddAuthorization(TranslationsAuthorizationPolicies.Configure)`.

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

Read-only `/api/localization/config` and
`/api/localization/resources/{culture}/{resourceName}` are opt-in features of
`Ramsha.AspNetCore.Mvc`, not the Translations API. They work with JSON-only
localization and automatically use the registered database language provider/store
when Translations is enabled. Resource exposure is explicitly allowlisted and
access-controlled. See [configuration and i18next usage](localization-api.md).

Browser bootstrap settings are served by the separate
`/api/application-configuration` controller under a `localization` section. Clients
can discover authorized resources, include texts, or load several resources through
`GET /api/localization/resources`. The original config/single-resource URLs remain
available. See [bootstrap and batch configuration](localization-api.md).
