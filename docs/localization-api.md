# Localization HTTP endpoints

`Ramsha.AspNetCore.Mvc` includes read-only localization endpoints. They work with
`Ramsha.Localization` alone (JSON/embedded resources and configured languages),
and use database resources/languages when `Ramsha.Translations` is added later.
The MVC feature has **no dependency on the Translations module**.

Both endpoints are **disabled by default**. Merely adding MVC or registering a
resource does not expose translations over HTTP. Translation/language management
and database writes remain the responsibility of `Ramsha.Translations`.

## Enable and select resources

Enable `LocalizationModule` and caching through your normal module dependencies,
as well as `AspNetCoreMvcModule`. Register resources normally, then configure:

```csharp
using Ramsha.AspNetCore.Mvc;

context.Services.Configure<RamshaLocalizationEndpointOptions>(options =>
{
    options.Enabled = true;

    // Public language selector / login page.
    options.Configuration.AllowAnonymous = true;
    options.ExposeResource<AppUiResource>(allowAnonymous: true);

    // Requires an authenticated identity.
    options.ExposeResource<InventoryUiResource>();

    // Requires authentication AND the application's named policy.
    options.ExposeResource<PayrollUiResource>(policyName: "Payroll.Read");
});
```

`ExposeResource<TResource>` uses `[ResourceName]` (or the type's fully qualified
name when the attribute is absent). For string-based configuration:

```csharp
options.Resources["InventoryUi"] = new RamshaLocalizationEndpointAccess
{
    AllowAnonymous = false,
    PolicyName = "Inventory.Read"
};
options.Configuration.PolicyName = "Localization.Read";
```

Configuration and each resource have independent access settings. The defaults
require authentication; `PolicyName`, when supplied, is an **additional** policy
check even with `AllowAnonymous = true`. Register named policies in your app and
run authentication middleware before endpoints. Failed access returns 401/403;
these endpoints do not redirect to login pages. Missing authorization services for
a configured policy fail closed with 503; a missing named policy is an application
configuration error.

The controller deliberately bypasses the host's *fallback* authorization policy
and applies these explicit per-resource settings itself, allowing public login
resources. Set the required policies explicitly here; do not rely on a fallback
policy to add requirements to an exposed resource. Disabled/unlisted resources
return 404 before reader resolution. The options allowlist is case-sensitive.

Exposing a resource exposes its **merged inherited content** too. Only expose UI
resources whose entire hierarchy is safe for the selected audience. Do not expose
backend/internal resources or make public UI resources inherit confidential ones.
Nothing automatically exposes all registered resources or guesses UI names.

## GET /api/localization/config

Returns the current provider's supported languages and selected default:

```json
{
  "defaultCulture": "ar",
  "languages": [
    { "culture": "ar", "displayName": "العربية", "direction": "rtl" },
    { "culture": "en", "displayName": "English", "direction": "ltr" }
  ]
}
```

Display names come from the provider; they are not generated/transformed into the
request language. Cultures are normalized and deduplicated. Empty/invariant/invalid
entries are not advertised. If the provider is empty, configured supported/default
languages are used, matching the existing request-localization fallback. Otherwise
configured languages are **not** appended to an active provider's list. A default
outside the supported list falls back to its first valid language. No viable
language or no localization-reader registration returns 503.

No controller-level language/default cache is introduced: changing the registered
provider to the Translations provider needs no frontend URL change, and subsequent
requests observe provider updates (subject to that provider's own behavior).
Changing the user's language is not the same as editing the global default.

## GET /api/localization/resources/{culture}/{resourceName}

Example:

```http
GET /api/localization/resources/ar/InventoryUi
```

Returns the raw effective dictionary, **not** a `RamshaResult` envelope:

```json
{
  "actions.save": "حفظ",
  "greeting": "مرحبًا {{name}}",
  "items_one": "عنصر واحد"
}
```

- The resource must be explicitly allowlisted **and** registered.
- The route's culture is explicit; `Accept-Language` does not replace it.
- Only normalized supported cultures are served. Unsupported/inactive/malformed
  cultures or missing resources return 404. Configure i18next to request allowed
  cultures (for example `ar` rather than an unsupported `ar-YE`).
- The existing loader applies resource inheritance, parent-culture fallback and
  configured store order. JSON-only needs no database. When a database store is
  enabled after JSON, its overrides participate in the same loader.
- Raw string values are returned without formatting. `{{name}}`, dotted keys,
  plural/context suffixes, and .NET templates remain untouched.
- Dictionary keys are never camel-cased or transformed by host JSON key policies.
  These endpoints use web-default camelCase DTOs and retain exact dictionary keys,
  independently of the host's MVC JSON settings.
- Data comes from definitions/loader, never a client-provided filesystem path.
- Responses set `Cache-Control: no-store`. Existing **loader-side** cache settings,
  invalidation behavior and culture-provider priority are not changed. Configure
  reverse-proxy/output caches not to override this restriction.

## React / i18next

For flat string dictionaries, adapt the existing i18next instance:

```javascript
import HttpBackend from 'i18next-http-backend';

// Merge with the application's existing plugins/configuration.
i18n.use(HttpBackend).init({
  backend: {
    loadPath: '/api/localization/resources/{{lng}}/{{ns}}'
  },
  ns: ['AppUi', 'InventoryUi'],
  defaultNS: 'AppUi',
  supportedLngs: ['ar', 'en'], // Prefer values from /api/localization/config.
  fallbackLng: 'ar',          // Prefer the server's defaultCulture.
  keySeparator: false
});
```

Use the host's API base URL/proxy and authentication setup; configure credentials
or request headers on HttpBackend for protected resources. An Axios interceptor
alone does not affect HttpBackend's fetch requests. For authenticated UI resources,
load their namespaces after login rather than preloading them anonymously.

```javascript
await i18n.changeLanguage(language);
document.documentElement.lang = language;
document.documentElement.dir = i18n.dir(language);
```

Send `Accept-Language` on normal API requests to localize backend error messages,
while respecting the host's existing request-culture-provider priority. Display
already-localized API messages directly, not via `t(message)`.

Database translation writes still invalidate through the Translations module's
normal committed write path. Existing browsers need `i18n.reloadResources(...)`
and appropriate react-i18next bindings or the application's notification/refresh
mechanism. No SignalR dependency, polling, TTL reduction, global culture change,
or new management endpoints are introduced by this read-only feature.

## Non-HTTP use

`IRamshaLocalizationReader` and its DTOs live in `Ramsha.Localization` and are
registered by `AddRamshaLocalizationServices` / `LocalizationModule`:

```csharp
var configuration = await reader.GetConfigurationAsync();
var dictionary = await reader.GetResourceAsync("InventoryUi", "ar");
```

The reader is transport-independent and does not apply the HTTP allowlist or
policies. HTTP callers must authorize access separately. It uses the supported
language provider and existing loader without modifying `CurrentCulture` or
`CurrentUICulture`. It does not convert nested JSON/array resources into i18next
shapes; use the localization store's string-dictionary contract.

## Regression coverage

`LocalizationEndpointTests` exercises JSON-only HTTP reads, real resource loading
and inheritance, regional fallback, exact raw keys/templates, disabled/missing
registrations, access policies, host fallback authorization, live language-provider
changes, and database overrides. A SQLite case exercises the actual Translations
language provider, store and production EF repositories (with a fixed context
provider and ambient read UoW), including changes in active/default languages.
No Translations service is required in the JSON-only cases.

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --configuration Release --filter FullyQualifiedName~LocalizationEndpointTests
```
