# Application configuration and localization reads

Ramsha provides a bootstrap document for browser clients and separate localization
resource reads in `Ramsha.AspNetCore.Mvc`. This follows a bootstrap/lazy-loading
pattern; it is **not** a wire-compatible implementation of ABP APIs.

- **`ApplicationConfigurationController`** owns application settings. Its
  localization section can include authorized resource metadata and texts. Future
  application settings belong alongside that section, not in the localization controller.
- **`ApplicationLocalizationController`** owns all client translation reads: the
  own/base/dynamic bundle at `/api/localization` and the merged single/batch
  dictionaries at `/api/localization/resources`. There is no separate
  `LocalizationController`.
- **`Ramsha.Localization`** provides transport-independent reading and merging.
- **`Ramsha.Translations`**, when enabled, supplies database languages/overrides
  and management writes. There is no Translations dependency in the read feature.

JSON-only and database-backed configurations use the same frontend URLs.
With `AspNetCoreMvcModule`, bootstrap and localization reads are enabled automatically,
including JSON-only hosts. Language configuration and **explicitly client-classified**
resources are public by default, so login pages can translate before authentication.
Merely registering a resource does not publish it. An explicit resource map can
restrict discovery/access but cannot opt in a server-only definition. Administration remains under
a separate management policy.
See [minimal Translations integration](translations.md#minimal-application-integration).

Translations is not needed to enable client reads. The options below are optional
customizations, not mandatory wrapper-module boilerplate. Standalone manual MVC
registrations outside the module pipeline must register the client services and
choose their endpoint options explicitly.

## Optional access customization

Enable Localization/caching and MVC through normal module dependencies, register
each client resource once in its owning module:

```csharp
context.Services.Configure<RamshaLocalizationOptions>(options =>
{
    options.Resources.Add<AppResource>().ExposeToClient()
        .SetEmbeddedJson<AppResource>("Shared.Resources.App");
    options.Resources.Add<InventoryUiResource>().ExposeToClient().Extend<AppResource>();
    options.Resources.Add<BackendResource>(); // Server localization only; never delivered to clients.
});
```

`ResourceDefinition.IsClient` defaults to false. `ExposeToClient()` opts in only
that definition, not its bases; `ExposeToClient(false)` removes eligibility.
Each module owns this classification; ERP does not repeat the resource list.
Ramsha's built-in common error resource is client-classified by its own module.
No endpoint options are needed for login-page translations.
For optional access customization:

```csharp
using Ramsha.AspNetCore.Mvc;

context.Services.Configure<RamshaApplicationConfigurationOptions>(options =>
{
    options.Enabled = true;
    options.Access.AllowAnonymous = true; // Already the default for pre-login bootstrap.
    // options.Access.PolicyName = "Application.Read";
});

context.Services.Configure<RamshaLocalizationEndpointOptions>(options =>
{
    options.Enabled = true;
    options.ConfigAccess.AllowAnonymous = true;
    options.ExposeResource<AppUiResource>(allowAnonymous: true);
    options.ExposeResource<InventoryUiResource>(allowAnonymous: false); // Explicitly restricted.
    options.ExposeResource<PayrollUiResource>(policyName: "Payroll.Read");
    options.MaxResources = 64;
});
```

`ExposeResource<T>` uses `[ResourceName]` (otherwise the type's fully-qualified
name). String-based configuration is also supported:

```csharp
options.Resources["InventoryUi"] = new RamshaLocalizationEndpointAccess
{
    AllowAnonymous = false,
    PolicyName = "Inventory.Read"
};
```

The bootstrap document's access, localization section access, and each resource's
access are independent and public by default. Set `AllowAnonymous=false` to require
sign-in for a document, section or resource. `PolicyName` is an additional check, **even when `AllowAnonymous` is true**. Register named policies
and authentication normally; middleware must populate the user before endpoints.
These APIs return 401/403 instead of login redirects.

The controllers intentionally bypass the host's fallback authorization policy
and enforce these explicit checks, to support public login resources. Specify any
required policies in these options rather than relying on a fallback policy.
Missing authorization services fail closed with 503 for a configured policy;
a missing named policy is an application configuration error.

Explicit resource names use a case-sensitive allowlist. With the MVC module and
no explicit map, only definitions marked `ExposeToClient()` are discovered, with
anonymous access by default. A nonempty map replaces discovery; it can restrict
these resources, never override `IsClient=false`.

Reads fail closed for a client resource with any unclassified ancestor, including
transitive ancestors: explicit single/batch reads return 404, discovery/bootstrap
omit the resource, and its texts are not loaded. Classify a common base separately
only when **all** its texts are client-safe. Access policies on listed client bases
also apply to children, preventing inherited reads from bypassing a base policy.
A client-safe base omitted from an explicit map can still contribute inherited
values, but is not independently listed/readable. Server localization and protected
translation management still work for unclassified resources.
Never put secrets in client-classified resources.

The bootstrap document is also public by default. Contributors must return only
client-safe data; if a host adds private configuration, protect the document via
`RamshaApplicationConfigurationOptions.Access` or enforce access inside its contributor.
This does not make Translations/Languages administration endpoints public.

## GET /api/configuration

The settings endpoint is separate from the localization resource controller:

```http
GET /api/configuration?culture=ar&includeLocalizationResources=false
```

```json
{
  "localization": {
    "defaultCulture": "ar",
    "languages": [
      { "culture": "ar", "displayName": "العربية", "direction": "rtl" },
      { "culture": "en", "displayName": "English", "direction": "ltr" }
    ],
    "currentCulture": {
      "culture": "ar",
      "displayName": "العربية",
      "direction": "rtl"
    },
    "resources": {
      "AppUi": { "baseResources": [] }
    }
  }
}
```

- `includeLocalizationResources` defaults to **false**: metadata only; no text
  dictionaries are loaded. Set true to populate each resource's `texts` dictionary.
- `resources` contains only registered, explicitly exposed resources this caller
  can access. Unauthorized/unregistered names are omitted from discovery.
- `baseResources` contains direct base names only when those resources are also
  exposed and authorized. Hidden ancestor names are not disclosed. Values are
  already merged by the loader, so the frontend need not implement inheritance.
- If localization is disabled or the caller cannot access its configuration,
  the section is omitted. The document can return a document with only `extraProperties` independently of localization;
  future settings can be added as sibling sections without changing resource APIs.
- An accessible but unavailable localization reader/language configuration returns
  503 rather than pretending the section loaded successfully.

With inline texts enabled:

```json
{
  "localization": {
    "defaultCulture": "ar",
    "languages": [
      { "culture": "ar", "displayName": "العربية", "direction": "rtl" }
    ],
    "currentCulture": { "culture": "ar", "displayName": "العربية", "direction": "rtl" },
    "resources": {
      "AppUi": {
        "baseResources": [],
        "texts": { "actions.save": "حفظ", "greeting": "مرحبًا {{name}}" }
      }
    }
  }
}
```

Display names come from the language provider, not from a new translation of
language names. The provider's supported/default cultures are normalized and
deduplicated. Invalid/invariant entries are not advertised. An empty provider
uses configured supported/default languages, matching existing request-localization
fallback. A nonempty provider is not supplemented with configured inactive
languages. An unsupported default selects the first valid supported language.
No viable language results in 503.

### Culture selection

Explicit `culture` must be valid and supported; otherwise 404. Without it, the API
uses `CurrentUICulture` as selected by request localization, then its supported
parent, then the provider default. It does not re-read Accept-Language or override
cookie/query/header priority, nor mutate ambient culture. The returned
`currentCulture` describes the language of these resources, not a saved user setting.

## GET /api/localization/resources — batch reads

```http
GET /api/localization/resources?culture=en&resourceNames=AppUi&resourceNames=InventoryUi
```

Use repeated `resourceNames` query parameters (not a comma-separated string).

```json
{
  "culture": "en",
  "resources": {
    "AppUi": { "actions.save": "Save" },
    "InventoryUi": { "page.title": "Inventory", "greeting": "Hello {{name}}" }
  }
}
```

- Omit `resourceNames` to load all resources the caller may access; denied resources
  are excluded just as in bootstrap discovery. No exposed resources means an empty map.
- With explicit names, **every** requested resource must be exposed, registered
  and authorized. Denied/unknown requests fail with 401/403/404, not a partial map.
  Names are validated/authorized before loading texts.
- Blank names return 400. Duplicate names are loaded once. The raw submitted name
  count (before deduplication), an automatically selected batch, and inline bootstrap
  text loads are bounded by `MaxResources` (default 64). Too many returns
  400; an invalid configured limit fails closed with 503 when loading is requested.
- Reads are serial to support scoped DbContexts. “No partial response” is **not**
  a promise of a database transaction or a snapshot across concurrent admin writes.
- The default localization reader validates all names and takes one language-provider
  snapshot per batch rather than resolving languages for every resource.

## GET /api/localization/resources/{culture}/{resourceName}

The single-resource endpoint remains available for standard i18next lazy loading:

```http
GET /api/localization/resources/ar/InventoryUi
```

```json
{
  "actions.save": "حفظ",
  "greeting": "مرحبًا {{name}}",
  "items_one": "عنصر واحد"
}
```

It returns a raw dictionary without an envelope. The route's culture is explicit;
unsupported/inactive/malformed cultures and unlisted/unregistered resources return
404. Per-resource authentication/policies apply, independently of bootstrap access.

Language configuration is available only in the `localization` section of
`GET /api/configuration`. There is no separate language-configuration endpoint.

## Raw templates, providers and caching

All reads use the existing loader for resource inheritance, parent-culture fallback
and configured store ordering. Adding Translations changes the registered provider
and store, not the URLs. Existing JSON-only hosts do not need a database.

String values remain raw: `{{name}}`, dotted keys and plural/context suffixes are
not formatted or transformed. Resource names, dictionary keys and nested maps are
not renamed by host dictionary naming policies. DTOs use web-default camelCase.
The data is never read from a client-supplied filesystem path.

All responses are `Cache-Control: no-store`. Existing loader caching/invalidation
and request-culture priorities are unchanged; configure proxies/output caches not
to override no-store. No SignalR, polling, cache TTL reduction, user-preference
storage or database management API is added by this read feature.

## React / i18next

A client can bootstrap resources with one request:

```javascript
const response = await fetch('/api/configuration?includeLocalizationResources=true');
if (!response.ok) throw new Error('Could not load application configuration');
const { localization } = await response.json();
if (localization) {
  for (const [namespace, resource] of Object.entries(localization.resources)) {
    if (resource.texts) {
      i18n.addResourceBundle(localization.currentCulture.culture, namespace, resource.texts, true, true);
    }
  }
  await i18n.changeLanguage(localization.currentCulture.culture);
  document.documentElement.lang = localization.currentCulture.culture;
  document.documentElement.dir = localization.currentCulture.direction;
}
```

Adapt the application's existing initialized i18next instance and language
preference startup flow; do not create another instance. For a batch, loop over
`response.resources` and use `response.culture`. Do not feed the whole bundle into
a normal single-namespace HTTP-backend adapter.

For lazy loading, standard `i18next-http-backend` still works:

```javascript
backend: { loadPath: '/api/localization/resources/{{lng}}/{{ns}}' },
keySeparator: false
```

Use bootstrap languages/default to configure supported languages/fallback, and
load protected namespaces after login. Use the deployment's API base URL/proxy,
credentials and authentication setup. Axios interceptors do not automatically
apply to HttpBackend's fetch calls.

Send Accept-Language on normal API requests while respecting the host's culture
provider priority. Display already-localized API messages directly, not with
`t(message)`. Persist personal language preference in the application, not by
changing the server's global default language.

Database writes through the normal Translations path invalidate server resources.
Existing browsers still need reloadResources or the application's refresh/notification
mechanism. Remove protected resource bundles on logout/user switch as appropriate;
server-side filtering does not erase resources already downloaded to a browser.

## Non-HTTP use

`IRamshaLocalizationReader` is transport-independent:

```csharp
var configuration = await reader.GetConfigurationAsync();
var dictionary = await reader.GetResourceAsync("InventoryUi", "ar");
var dictionaries = await reader.GetResourcesAsync(["AppUi", "InventoryUi"], "ar");
```

It validates registration/supported cultures, not HTTP exposure or policies.
Existing custom readers need not implement the batch method; its default interface
implementation delegates to their single-resource method. No nested JSON/array
conversion or special i18next metadata is introduced.

### Canonical routes and options

There are exactly four client-read endpoints, all GET:

| Route | Purpose |
| --- | --- |
| `/api/configuration` | Application settings, languages, optional inline localization |
| `/api/localization` | Own/base resource bundle; `cultureName` and `onlyDynamics` |
| `/api/localization/resources` | Merged batch; `culture` and optional `resourceNames` |
| `/api/localization/resources/{culture}/{resourceName}` | One merged resource |

The old `/api/application-configuration`, `/api/app-config`,
`/api/app-localization` (including its `/resources` subroutes), and
`/api/localization/config` routes have been removed, without redirects or compatibility aliases. Update client URLs;
read DTOs and access rules are unchanged (language metadata now comes from the
bootstrap document's `localization` section).

Use `Enabled` and `Access` for application configuration; use `Enabled`,
`ConfigAccess`, `Resources`, and `MaxResources` for localization options.
These are the only option property names; the previous longer names have been removed.

## ABP-style application localization service

The bootstrap controller delegates to `IApplicationConfigurationService`.
The separate `IApplicationLocalizationService` serves:

```http
GET /api/localization?cultureName=en&onlyDynamics=false
```

It returns `{ currentCulture, resources: { Name: { texts, baseResources } } }`.
Normally, `texts` contains only that resource's own text (with parent-culture
fallback); clients resolve inheritance using `baseResources`. If an ancestor is
client-classified but omitted from an explicit endpoint map, inherited values are
flattened instead, without disclosing its name. A server-only or unauthorized
ancestor blocks the child entirely; it is never flattened into public text. Existing raw/single/batch endpoints stay fully merged and
remain the simplest option for i18next clients without inheritance handling.

`onlyDynamics=true` returns only values that differ from the static contributors.
JSON is static; the Translations store is dynamic. This is a delta for a client
with matching static resources, not a complete translation dictionary. Missing or
unsupported `cultureName` returns 400. Existing per-resource/configuration access
and count limits apply. No ambient culture is changed.

Bootstrap contributors can extend the document without editing the controller:

```csharp
public sealed class ClientSettingsContributor : IApplicationConfigurationContributor
{
    public Task ContributeAsync(ApplicationConfigurationContributorContext context)
    {
        context.Configuration.ExtraProperties["clientTheme"] = "system";
        return Task.CompletedTask;
    }
}

// Optional; normal localization requires no contributor configuration.
services.Configure<RamshaApplicationConfigurationOptions>(o =>
    o.Contributors.Add(new ClientSettingsContributor()));
```

Each contribution can resolve scoped services from `context.Services`.
See [ABP source review and intentional differences](abp-localization-design.md).


## Physical JSON live reload

Physical resource directories are watched before the resource cache lookup, including
when the first read in a process is served by a warm cache. Initially missing resource
directories are tracked through an existing ancestor; creating or renaming the directory
into place invalidates the affected resource tags. Shared-directory and inherited
resources retain tag-based invalidation. File events are filtered to registered paths.

This refreshes subsequent server reads; it does not push new texts into an already-loaded
browser bundle. The client must request localization again. Edit the physical path used
by the running application, not an unrelated source/output copy. Relative paths still
resolve against the process working directory.

Embedded JSON is compiled into assemblies and is not hot-reloaded from source. Rebuild
and reload the assembly, or configure a physical JSON override for live text changes.
FileSystemWatcher depends on filesystem notifications; network/container mounts that do
not deliver them are not made reliable by this change.
