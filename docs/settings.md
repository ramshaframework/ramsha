# Settings and Settings Management

`Ramsha.Settings` owns definitions, typed resolution and explicit client projection.
`Ramsha.SettingsManagement` adds global/user database overrides, protected management
and persistence. JSON-only/configuration hosts do not need the management module.

## Definitions

Implement `ISettingDefinitionProvider` in the owning module. Loaded providers are
registered and added to `RamshaSettingsOptions.DefinitionProviders` automatically;
an explicit `TryAdd<MyDefinitions>()` is safe too. Root and grouped definitions are
both supported. Names are case-sensitive and globally unique (1–192 characters).
Group names organize configuration paths, not setting identity.

```csharp
public class UiSettings : ISettingDefinitionProvider
{
    public void Define(ISettingDefinitionContext context)
    {
        context.Setting("Ui.Language", "ar").ExposeToClient().UserEditable();
        context.Group("Mail", group =>
        {
            group.Setting("Enabled", false);
            group.Setting<string>("Password").Encrypt();
        });
    }
}
```

Configuration paths are `name` for root definitions, `group:name` for grouped
ones. An empty `Providers` list allows all registered value providers. Explicit
lists restrict them, including `C` (configuration) and `M` (definition default).
Group `.Providers([...])` supplies restrictions to its currently defined settings
that have empty provider lists, preserving explicit per-setting restrictions.

With management installed, resolution order is **U → G → C → M**:
current authenticated user, global override, configuration, definition default.
Without it the order is C → M. Missing is distinct from false, zero or an empty
string. Reading an incompatible CLR type returns a validation error. Existing
custom `ISettingValueResolver` implementations remain source-compatible; providers
of value types must override `TryResolveAsync<T>` to report presence explicitly.
Custom stores may override `TryGetValueAsync<T>` to avoid the legacy adapter's
presence/read pair. Object reads return values of the definition's CLR type.

## Management access and scopes

Use the SettingsManagement module dependency and replace
`ISettingsManagementDbContext` with the application's context as with other modules.
Include `ConfigureSettingsManagement()` in its model. The module owns API discovery,
store/resolver registration and the default authorization policy.

Existing management routes remain `/api/settings`, with GET list/single,
POST single and DELETE single. Provider names/keys are checked consistently for
all operations; unknown providers and disallowed definition/provider pairs are
rejected. A key has at most 192 characters and a provider name at most 32.

- **G:** global scope, no provider key; stored as empty string, never SQL NULL.
- **U:** an explicit user ID, or the current user when omitted. An unauthenticated
  runtime read skips U entirely. Other custom providers remain extensible.
- Every application-service entry point checks authentication, including direct
  calls outside HTTP. Cross-user/global/custom-scope administration requires
  the operation's explicit permission: `settings` for reads/discovery,
  `settings:update` for writes, `settings:reset` for reset (including JSON null).
  SettingsManagement.Contracts registers the definitions; Shared owns names and labels.
  These administration grants accept global U/R, not scoped organization grants. The
  old claim policy was removed. No role, permission or claim is granted automatically.
- Ordinary authenticated users may manage only their own U overrides of
  definitions explicitly marked `.UserEditable()`. This is not authorization to
  change arbitrary configuration. Lists filter to permitted definitions.
- Domain managers/stores are trusted server APIs, not browser authorization
  boundaries. Never expose them through an unprotected custom endpoint.
- Secret settings are **write-only** in the application API even for admins;
  single reads return null and lists return null with `isSecret: true`.
  Trusted server-side typed resolution decrypts them when needed.

`SetAsync<T>` validates and serializes a CLR value. The non-generic string overload
accepts **JSON**, so use `SetAsync<string>(..., "en", ...)` for a plain string or
pass `"\"en\""` to the JSON overload. Setting values replace the entire previous
value, including objects/arrays; there is no implicit JSON merge. Null / JSON null
removes the exact override and restores fallback. `replaceExist: false` preserves
an existing override, including on reset requests. DELETE is idempotent.

Writes have a transaction/UoW even in jobs, and join an existing unit of work
without committing the caller's transaction. The model has a unique scope identity
and an optimistic concurrency stamp. Conflicting writes return 409 rather than
silently creating duplicates or overwriting stale values; reload/retry deliberately.
There is no settings value cache to invalidate: subsequent reads use persisted data.
Definitions alone are cached. Add distributed caching only with post-commit,
provider-scoped invalidation; do not cache a user's resolved values globally.

## Building without an additional Data Protection NuGet package

The Data Protection adapter and its registration live in the dedicated
`Ramsha.SettingsManagement.AspNetCore` integration layer:

```text
SettingsManagement.AspNetCore → SettingsManagement.Domain
SettingsManagement.AspNetCore → Ramsha.AspNetCore
```

`SettingsManagementAspNetCoreModule` depends on `SettingsManagementDomainModule`
and `AspNetCoreModule`; it registers the default `ISettingValueProtector` adapter.
The full `SettingsManagementModule` includes it automatically, so ERP needs no extra
adapter registration. This layer has no dependency on MVC, API or EF persistence.
Domain contains only the protection contract. API does not reference the settings
Domain project, and neither Domain nor Persistence registers Data Protection or
has an ASP.NET Core FrameworkReference.

The integration layer reuses `Ramsha.AspNetCore`'s existing ASP.NET Core dependency;
there is no new Data Protection NuGet package or added shared-framework reference
in Domain/Persistence. **TODO when NuGet access is restored:** reassess standalone
cryptography package integration while keeping domain logic independent of hosting.
Preserve the ciphertext prefix, protection purpose, stable application name and
key ring so implementation moves do not invalidate existing secrets. This workaround
does not disable or weaken encryption.

Builds using the ASP.NET Core adapter require the matching ASP.NET Core targeting
pack, and framework-dependent hosts using it need the shared runtime. Other NuGet
dependencies still need to be available. Domain/persistence-only workers can either
include `SettingsManagementAspNetCoreModule` for the default adapter (without MVC)
or supply their own infrastructure implementation of `ISettingValueProtector`.

## Secrets and client settings

`.Encrypt()` uses ASP.NET Core Data Protection with a per-setting purpose.
Encrypted definitions cannot also be public or self-editable, or contain plaintext
default values. This is validated when building definitions. Encryption protects
persisted overrides, not configuration files; use a secret store/environment
configuration for sensitive configuration values. Do not log secret request bodies.

**Production requirement:** persist and protect the Data Protection key ring,
share it between instances of the same application, and use a stable application
name. Losing keys makes encrypted settings unreadable. Different applications
must not share protection identity unintentionally. Example host configuration:

```csharp
services.AddDataProtection()
    .SetApplicationName("MyErp")
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
// Protect keys at rest using the deployment's certificate/KMS/OS facility.
```

Registering a setting does not expose it. `.ExposeToClient()` is an explicit
client-safety classification owned by its defining module. Only these definitions
are returned by `IClientSettingsReader`, and appear under
`extraProperties.settings` in `GET /api/configuration` when there are any.
The response is public before login by default; only classify values safe for
that audience (and for current-user delivery after login). Encrypted definitions
are always excluded. Do not export management `GetAllAsync` to bootstrap.

## Upgrade / database migration checklist

Framework changes do **not** apply consumer database migrations automatically.
Before deploying:

1. Back up Settings and audit existing names, provider scopes and oversized fields.
2. Reconcile duplicate `(Name, ProviderName, ProviderKey)` rows with an explicit
   application decision. Normalize legacy global NULL keys to `''`; do not merge
   conflicting values silently. Existing user IDs must remain their actual IDs.
3. Add and populate a unique 32-character `ConcurrencyStamp` for existing rows.
4. Apply the required/max-length properties and unique composite index generated
   from `ConfigureSettingsManagement()`. The nonnullable normalized key avoids
   database-specific NULL uniqueness behavior. Use an identity collation consistent
   with the application's setting names and opaque user IDs (case-sensitive/binary
   when IDs are case-sensitive); do not let database collation alias two user scopes.
5. For definitions newly marked encrypted, migrate existing plaintext JSON through
   `ISettingValueProtector.Protect(name, json)` using the deployment's stable key
   ring. Already protected values must not be encrypted twice. Runtime reads fail
   closed on legacy plaintext instead of silently accepting it.
6. Deploy the application, policy assignments and protected key-ring configuration
   together. Old binaries must not keep writing the old schema/encryption format.

Settings tests cover definition discovery, grouped/root definitions, scalar
presence/fallback, real SQLite persistence and rollback, scope authorization,
secret protection/redaction/client projection, unique identity and stale updates.

## Module groups and definition catalogs

Groups are first-class definition metadata, not database scopes or authorization grants:

```csharp
context.Group("Inventory", group =>
{
    group.DisplayName("Inventory settings").Description("Stock transaction policy");
    group.Setting("Inventory.AllowNegativeStock", false);
    group.Setting("Inventory.PageSize", 25).ExposeToClient().UserEditable();
});
```

Names remain globally unique across root definitions and groups. Moving an existing name to another
 group does not rename its stored overrides, but **does change its Configuration lookup path**
(`Inventory:Inventory.PageSize` in this example), so move configuration values accordingly.
Group names use ordinal, case-sensitive matching and must contain 1–192 non-whitespace characters
(the total length is limited to 192; whitespace-only names are invalid).

### Protected management catalog

All of these endpoints require authentication and the same provider-scope authorization as existing
settings management; the `Ramsha.Settings.Manage` policy or own self-editable non-secret U settings:

- `GET /api/settings/groups?providerName=G`: authorized group metadata (`name`, `displayName`,
  `description`, `settingCount`). Empty/inaccessible groups and groups without any definition allowed
  for the selected provider are omitted; counts include only accessible definitions.
- `GET /api/settings/groups/{groupName}/definitions?providerName=G`: authorized definitions including
  `name`, `groupName`, `valueType` (CLR full name, not an executable type selection), `defaultValue`,
  `description`, `isSecret`, client/self-edit flags, and provider allowlist. Encrypted defaults are null.
- `GET /api/settings?providerName=G&groupName=Inventory`: restrict the existing list to a group.
  Omit `groupName` to preserve the existing unfiltered list, including root settings.

`providerKey` is optional as before: omit it for current-user U or global G (G normalizes to empty).
Custom ERP providers can reuse these operations, but remain responsible for defining and enforcing
company/branch authorization policies. A group filter never grants permission to a provider scope.
Unknown group names return 404 and whitespace/overlong group filters return 400 after scope authorization.
Known groups with no accessible definitions return an empty definition/value list.
The literal GET segment `groups` is reserved for the catalog; avoid a setting named exactly `groups`.

`SettingValueDto` now adds `groupName` and `hasOverride`. The latter reflects presence in the **exact
requested provider scope**, including false/zero/empty values or a stored value equal to the default.
The existing `value` behavior is unchanged: absent overrides yield the definition default, **not** the
runtime U→G→C→M result. Secrets always have null `value`/`isSecret=true`; built-in presence checks query
only row existence and never decrypt them. Custom management resolvers/stores can override
`HasValueAsync`; its compatibility default infers presence from a non-null exact-scope read.
There is no new generic bulk write, effective-values HTTP endpoint, or public definition export.

### Trusted runtime group reads

Inject `ISettingGroupReader` in server-side code:

```csharp
var values = await groupReader.GetAsync("Inventory");
var allowNegativeStock = (bool)values["Inventory.AllowNegativeStock"]!;
```

It uses each setting's existing resolver chain/allowlist (including custom ERP resolvers), not management
default-value reads. Only the chosen group's definitions are resolved. Unknown groups throw
`KeyNotFoundException`; known empty groups return an empty dictionary. This is a trusted API: encrypted
values can be decrypted just like an individual runtime read. **Never return this dictionary directly
from an HTTP endpoint or client configuration contributor.** Use the explicit client-safe projection
for browser delivery and module services for business-policy validation and writes.

### Future dynamic definitions (not implemented persistence)

Runtime and administration consume `ISettingDefinitionStore`, not `InMemorySettingDefinitionStore`.
The catalog contract now includes `GetGroupsAsync`, `FindGroupAsync`, and `GetByGroupAsync`. Existing
custom stores implementing just `FindAsync`/`GetAllAsync` remain supported by default group methods;
override those methods to retain explicit group metadata/empty groups. Framework registration uses
TryAdd for the definition store, allowing a custom source to be registered before module setup, or
replaced/decorated afterward. Group consumers do not independently cache the catalog, allowing the
replacement to control refresh/invalidation.

Today the default catalog comes from code. No group/definition tables, EF model changes, or migrations
were added. A future dynamic implementation can merge persisted definitions and code through the same
contract. It must explicitly validate allowed value types/security flags/provider names, define name
collision/precedence rules (do not silently override static security policy), and manage cache invalidation.
Adding a definition dynamically does not create business behavior without code/rules that consume it.

## Explicit nested groups and batch resolution

Nested groups are definition-only hierarchy. Setting names remain globally unique and stored values
remain independent. No database/model/migration changes are required:

```csharp
context.Group("Pos", pos =>
{
    pos.DisplayName("Point of sale");
    pos.Group("Pos.Sales", sales =>
    {
        sales.Setting("Pos.Sales.MaxDiscountPercent", 100m);
        sales.Setting("Pos.Sales.AllowPriceOverride", true);
    });
    pos.Group("Pos.Receipt", receipt => receipt.Setting("Pos.Receipt.AutoPrint", true));
});
```

`Group` on a builder records an explicit `ParentName`. Pass the child's **full stable name**;
no parent prefix is automatically added, and dots never create a relationship. Parent links must
reference existing groups; duplicate names, missing parents, self-parenting and cycles are rejected.
The same graph validation is reusable through `SettingGroupHierarchy` by replacement definition stores.
Group `.Providers(...)` still affects only currently defined **direct settings**, never descendants.
There is no implicit inheritance of provider restrictions, client visibility or permissions.

`GetByGroupAsync(name, includeChildren)` and `ISettingGroupReader.GetAsync(name, includeChildren)`
include descendants only when explicitly requested; old signatures remain direct-only. Configuration
lookup still uses the setting's direct `GroupName`, not its ancestor path; moving a setting changes
that Configuration path, not its stable storage name.

HTTP catalogs remain a flat list for compatibility, adding `parentName` and `totalSettingCount`.
`settingCount` counts direct accessible settings; `totalSettingCount` counts accessible settings across
the subtree. A parent with no direct accessible settings is included when an accessible descendant
exists, allowing clients to reconstruct the tree. Inaccessible sibling branches remain hidden.

Both grouped list and definition endpoints accept `includeChildren=false` by default:

```http
GET /api/settings?groupName=Pos&providerName=G&includeChildren=true
GET /api/settings/groups/Pos/definitions?providerName=G&includeChildren=true
```

`includeChildren=true` on the value list without `groupName` returns 400. Each descendant is still
filtered by scope authorization and its own flags/allowlist. Group selection never grants permission.

### Efficient runtime reads

```csharp
var allPos = await groupReader.GetAsync("Pos", includeChildren: true);
var selected = await resolver.ResolveManyAsync(new[]
{
    "Pos.Sales.MaxDiscountPercent", "Pos.Receipt.AutoPrint"
});
```

`ISettingResolver.ResolveManyAsync` processes the existing provider chain in order, passing only
unresolved definitions permitted for each provider. False, zero, empty string and found-null values
retain presence semantics. Unknown names produce null, matching individual object reads; an empty
selection performs no provider reads. There is no new cross-request/scope cache or snapshot transaction.
A group result is convenient for typed ERP snapshot readers, not a promise of transactionally frozen
configuration while other requests write. No generic framework reflection-to-options binder is added.

Optional batch contracts preserve custom integrations:
- `IBatchSettingValueResolver`: runtime value provider optimization; return only found keys. A key
  present with null is found and stops fallback. Unrequested/disallowed keys are ignored by the resolver.
- `IBatchSettingStore`: exact provider/key reads, no defaults or cross-provider fallback.
- `IBatchSettingManagerStore`: exact-scope persistence reads with explicit secret-value inclusion.
- `IBatchSettingManagerResolver`: management list optimization; secrets must be redacted.

The built-in U/G runtime resolvers and persisted store use one SELECT per provider/key per chunk of up
to 256 requested names. Anonymous U requests perform no user query. SQL queries constrain names,
provider and normalized key; unrelated groups/users are not fetched. Built-in management listings also
batch authorized definitions, preserving secret presence without decryption. Runtime reads may decrypt
secrets and are trusted server-only APIs; never expose an entire runtime group dictionary to clients.

Legacy resolvers/stores/top-level resolvers continue through single-read compatibility paths; no
Task.WhenAll is used against shared EF contexts. Subclasses of the built-in U/G runtime/management
resolvers fall back to their individual virtual reads to avoid bypassing custom overrides; they may
override the batch method explicitly to optimize their own implementation. Custom ERP providers can
opt into batching without changes to group APIs. Defaults/Configuration remain inexpensive individual
in-memory reads, and bulk resolution does not make a whole subtree a single serialized value.

## Localizable display names

Both setting and group builders accept plain strings (unchanged) or deferred text from the lightweight
`Ramsha.Localization.Abstractions` contract:

```csharp
using Ramsha.Localization.Abstractions;

context.Group("Pos", pos =>
{
    pos.DisplayName(LocalizableString.Create<PosResource>("Settings:Pos"));
    pos.Group("Pos.Sales", sales =>
    {
        sales.DisplayName(LocalizableString.Create<PosResource>("Settings:Pos:Sales"));
        sales.Setting("Pos.Sales.MaxDiscountPercent", 100m)
            .DisplayName(LocalizableString.Create<PosResource>("Settings:Pos:Sales:MaxDiscountPercent"));
    });
});
```

Define keys in the resource's normal ar/en JSON files and register the resource through existing
localization configuration. Text is resolved using `IStringLocalizerFactory` and the current UI culture
when management DTOs are created, **not during singleton definition discovery**. Parent/subgroup names
are localized independently. Existing `DisplayName("literal")` calls still work. Calling one builder
overload after the other replaces the previous mode.

Group `displayName` remains a string/null in HTTP responses; setting definition DTOs additionally expose
`displayName` as a string/null. Resource types and deferred text objects are not serialized to clients.
The existing string `DisplayName` properties remain compatible; deferred text is stored separately in
`LocalizableDisplayName`, which takes priority when set directly. No localized text is written back to
cached definitions, setting names, group identities, values, provider keys or database rows.

Missing translation keys return the key through the normal localizer fallback. Without any localization
factory, the key is returned as well, so definitions remain usable in non-localized hosts. A host using
localization must register its referenced resource correctly. This feature adds only the localization
abstractions dependency to Settings, not Translations/EF/MVC or a database requirement. Dynamic translations are observed through the host's existing localizer
and cache invalidation path; no separate settings-label cache is introduced.


### Localizable descriptions

Groups (including nested groups) and individual settings support the same deferred text for descriptions:

```csharp
context.Group("Pos", group =>
{
    group.Description(LocalizableString.Create<PosResource>("Settings:Pos:Description"));
    group.Setting("Pos.PageSize", 25)
        .Description(LocalizableString.Create<PosResource>("Settings:PageSize:Description"));
});
```

Put these keys in the resource's normal ar/en JSON files. For example, use `"Number of rows per page."`
in English and `"عدد الصفوف في الصفحة."` in Arabic for `Settings:PageSize:Description`.
`.Description("literal text")` is still supported. Builder overloads replace the previous mode;
`Description` remains a string property and deferred metadata lives in `LocalizableDescription`.
Deferred descriptions take priority when both properties are assigned directly.

The existing group/definition DTO `description` fields remain string/null and are localized using the
request's current UI culture at response creation, never stored on the cached definitions. No label
or description inheritance is implied by nesting. Unset descriptions remain null, missing translations
or missing localization services fall back to the key, as with display names. Register the referenced
resource normally when localization is enabled. No setting values, client exposure, permissions,
provider behavior, schemas or migrations change.

SimpleAppDemo uses translated descriptions on the SettingsDemo group, Receipt subgroup and Demo.Language
setting. In Scalar compare these existing endpoints with ar/en culture query parameters:

```http
GET /api/settings/groups?providerName=G&culture=ar&ui-culture=ar
GET /api/settings/groups/SettingsDemo/definitions?providerName=G&includeChildren=true&culture=ar&ui-culture=ar
```

Use the usual SettingsDemo authentication headers. Only management catalog metadata carries descriptions;
this does not add descriptions to setting-value/client-configuration responses.

## Management editor and ERP integration

The additive provider/editor APIs and replaceable target/item authorization contract are documented in
[settings-management-editor.md](settings-management-editor.md). The no-code consumer handoff for an ERP
module, Company/Branch integration and administration UX is in [erp-settings-management.md](erp-settings-management.md).
No Company/Branch providers, bulk writer or new schema is added to framework defaults.

## Option / enum settings

See [Option settings](settings-options.md) for typed Single/Multi definitions, static enums, scoped dynamic sources, validation, and management search/lookup endpoints.
