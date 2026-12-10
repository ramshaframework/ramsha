# Option / enum settings

`Ramsha.Settings` supports explicit **Single** and **Multi** choices, from a
static list / enum or a DI-backed runtime source. Settings without `Options`
metadata keep their existing behavior. There are no new tables or migrations.

## Definitions (in the owning Contracts module)

```csharp
using Ramsha.Localization.Abstractions;
using Ramsha.Settings;

public enum ValuationMethod { Fifo = 1, Lifo = 2, Average = 3 }

public sealed class InventorySettings : ISettingDefinitionProvider
{
    public void Define(ISettingDefinitionContext context)
    {
        context.Group("Inventory", group =>
        {
            // A typed enum, not a string requiring consumer parsing.
            group.Setting("Inventory:ValuationMethod", ValuationMethod.Fifo)
                .SingleOption(o => o.FromEnum<ValuationMethod>(value =>
                    LocalizableString.Create<AppResource>($"Valuation:{value}")));

            group.Setting<ValuationMethod?>("Payroll:DefaultMode", null)
                .SingleOption(o => o.FromEnum<ValuationMethod>());

            group.Setting("Inventory:DocumentMode", "standard")
                .SingleOption(o => o
                    .Add("standard", "Standard", "Normal documents", order: 1)
                    .Add("legacy", "Legacy", order: 2, isEnabled: false));

            // Null is the default when no provider supplies a warehouse.
            group.Setting<Guid?>("Inventory:DefaultWarehouseId", null)
                .SingleOption(o => o.UseProvider<WarehouseSettingOptionsProvider>("warehouses"));

            group.Setting("Pos:AllowedMethods", Array.Empty<string>())
                .MultiOption(o => o.Add("cash", "Cash").Add("card", "Card"));

            group.Setting("Pos:AllowedWarehouses", new List<Guid>())
                .MultiOption(o => o.UseProvider<WarehouseSettingOptionsProvider>("warehouses")
                    .LoadInline(20));

            group.Setting("Payroll:OptionalCode", "")
                .SingleOption(o => o.Add("monthly", "Monthly").AllowEmpty());
        });
    }
}
```

`AppResource` is the consumer's resource. Supply translation keys such as
`Valuation:Fifo` in its Arabic/English resources. `Add(value, localizableLabel,
localizableDescription, order, isEnabled)` also accepts deferred localizable text.
Labels/descriptions localize per call without mutating the shared definitions.

`FromEnum<TEnum>()` supports a typed enum / nullable enum Single setting, a
`TEnum[]` / `List<TEnum>` Multi setting, or string equivalents storing enum names.
Aliases with the same underlying value produce one choice. Flags combinations
are allowed only if explicitly present as choices; use Multi for independent flags.

Register the definition provider in `RamshaSettingsOptions.DefinitionProviders`
as usual. Runtime providers are registered separately (in the owning implementation
module, after adding the normal settings services):

```csharp
services.AddSettingOptionsProvider<WarehouseSettingOptionsProvider>(); // scoped
```

Definitions reference provider types but never instantiate them or query the DB
while the singleton definition catalog is built. Keep provider contracts/types in
an assembly accessible to the definition, or use an interface/base class as the
registered source type with an explicit DI mapping to the implementation.
`UseProvider<T>()` accepts any reference type implementing `ISettingOptionsProvider`,
including an interface; register that exact type in DI. For a two-assembly module,
keep `IWarehouseSettingOptionsProvider : ISettingOptionsProvider` in Contracts,
reference that interface in `UseProvider<IWarehouseSettingOptionsProvider>()`,
and implement/register it in the implementation assembly:

```csharp
services.AddSettingOptionsProvider<IWarehouseSettingOptionsProvider, WarehouseSettingOptionsProvider>();
```

This avoids a Contracts-to-implementation dependency. The implementation must
implement `IWarehouseSettingOptionsProvider`.

## Dynamic provider contract

```csharp
public interface ISettingOptionsProvider
{
    Task<SettingOptionsPage> GetOptionsAsync(
        SettingOptionsContext context, SettingOptionsQuery query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SettingOption>> GetByValuesAsync(
        SettingOptionsContext context, IReadOnlyList<JsonElement> values,
        CancellationToken cancellationToken = default);
}
```

- `context.Definition` includes the name and declared CLR type.
- `ProviderName` / `ProviderKey` identify the **normalized exact management target**.
  A requested company can differ from the current active company. Honor this
  target; do not silently substitute ambient company/branch state.
- `Culture` is `CurrentUICulture`. Providers may additionally inject trusted
  current-user/tenant services and a DbContext/repository.
- Company/branch keys and their relationships remain ERP-owned; Ramsha adds no
  company/branch providers.
- The management service authorizes authentication, target, definition provider
  allowlist and per-setting Read access **before** search, lookup or inline loading.
  Direct use of `ISettingOptionsService` is a trusted server operation, not an
  authorization boundary.

For a DB source, implement search with a stable order (for example name + ID),
apply the authorized target/tenant filter **before** pagination, fetch `Take + 1`
to determine `HasMore`, and return at most `Take` items:

```csharp
// Inside the provider; `queryable` must already be filtered to context's target.
var rows = await queryable.OrderBy(x => x.Name).ThenBy(x => x.Id)
    .Skip(query.Skip).Take(query.Take + 1).ToListAsync(cancellationToken);
return new SettingOptionsPage(
    rows.Take(query.Take).Select(x => new SettingOption(
        x.Id, x.Name, IsEnabled: x.IsEnabled)).ToArray(),
    HasMore: rows.Count > query.Take);
```

Exact lookup must use the same target filter, query **all requested IDs in one
batch** (`values.Select(x => x.GetGuid())` for a GUID setting), and return matching
options, including disabled ones. Do not implement lookup by reading the first
search page. Values not found or not accessible are omitted; the framework returns
stale placeholders without disclosing inaccessible labels.

Queries accept Search (at most 200 characters), Skip >= 0, Take 1..100 (default 50).
Lookup / Multi selection allow at most 256 values. Providers must honor cancellation.
The framework normalizes values and rejects duplicate catalog IDs; providers own
DB-specific filtering, ordering and query efficiency.

## Serialization and typed access

- Single: one JSON scalar, e.g. `"Fifo"`, `5`, or `"guid-id"`.
- Multi: one JSON **array**, e.g. `["cash","card"]` or `["Fifo","Lifo"]`.
  The existing `Settings.Value` column stores this JSON; do not double-encode it.
- Supported stable scalar types: string, GUID, enum, bool and integer types.
- Multi CLR types: one-dimensional `T[]` or `List<T>` (non-nullable elements).
  Resolve with the **same declared CLR type**; no ad-hoc collection conversion.
- Option enum writes and management DTOs use member **names**. Existing numeric
  enum rows remain readable and valid numeric input canonicalizes on write.
  Ordinary non-option enum serialization remains unchanged.
- A static enum renamed in source changes its stored name: consumers must plan
  a data conversion or keep a stable manual string ID when renames are expected.

```csharp
var method = await resolver.ResolveAsync<ValuationMethod>("Inventory:ValuationMethod");
var warehouse = await resolver.ResolveAsync<Guid?>("Inventory:DefaultWarehouseId");
var allowed = await resolver.ResolveAsync<List<Guid>>("Pos:AllowedWarehouses");

await manager.SetAsync<ValuationMethod>(
    "Inventory:ValuationMethod", ValuationMethod.Lifo, "G", null);
await manager.SetAsync<string[]>(
    "Pos:AllowedMethods", ["cash", "card"], "G", null);
```

Use explicit `SetAsync<string>` for a typed string. The existing non-generic
`SetAsync(name, string?, ...)` overload accepts **raw JSON**, not a CLR string.

### Empty and reset semantics

Compatibility is intentional: null / JSON null / an omitted HTTP value means
**delete the exact override and restore inheritance**, for both option and ordinary
settings. It does not store an explicit-null override masking a parent value.
A nullable Single definition can have a null default and resolve to null if no
higher-priority source provides a value.

- Multi `[]` is a valid **present empty override**, distinct from reset.
- Multi rejects null elements, unknown/disabled elements and duplicate canonical
  values (including GUID casing aliases). Input order is retained, not sorted.
- Single `""` is accepted if explicitly listed, or via `.AllowEmpty()` for string
  Single settings. Without either it is invalid; GUID/enum emptiness uses nullable
  defaults/reset rather than an empty string.

## Validation and stale selections

Both `ISettingManager.SetAsync` and the standard manager store validate options
before mutation (so custom management resolvers cannot bypass the manager check,
and direct standard-store callers also validate). A provider may be invoked at
both boundaries; keep exact lookup batched and inexpensive. No ambient validation
cache is used to bypass target/transaction checks.

Static defaults are checked against enabled choices during definition building.
Dynamic defaults are trusted declarations; no runtime source is called at startup.
Configuration/custom runtime resolvers remain trusted value sources, not catalog
validation endpoints. All non-null new management writes reject unknown or disabled choices with HTTP 400 including
the setting name and invalid submitted value (secret setting values are redacted).
Malformed shape, duplicates and oversized selections also fail before persistence.

Existing persisted values are **not revalidated on every runtime read**, overwritten,
or silently replaced with defaults when a source changes. For the management UI,
lookup the selected values: missing/restricted choices have `IsStale=true` and
`IsEnabled=false`; disabled existing choices retain their label and have
`IsEnabled=false`. Neither can be saved again until corrected; Reset always works.
An enum member removed from the CLR enum entirely cannot deserialize an old named
row; retain members/disabled choices or migrate such values before removing them.

## Management API and UI

Existing definitions and editor DTOs gain nullable `options` metadata:

```json
{
  "selectionMode": "Single",
  "source": "Dynamic",
  "sourceKey": "warehouses",
  "allowEmpty": false,
  "items": [],
  "itemsLoaded": false,
  "hasMore": true
}
```

Static items are always inline, with `value`, localized `displayName`, optional
`description`, `order`, `isEnabled`, `isStale`. Dynamic items are lazy by default;
`.LoadInline(n)` includes at most n choices and an honest `hasMore`. No claim is
made that a partial inline page is the entire catalog. Do not load catalogs through
public client configuration merely because a setting is registered.

Both endpoints use existing settings authentication/target/item authorization and
`Cache-Control: no-store`:

```http
GET /api/settings/Inventory:DefaultWarehouseId/options?providerName=Company&providerKey=...&search=main&skip=0&take=20

POST /api/settings/Inventory:DefaultWarehouseId/options/lookup?providerName=Company&providerKey=...
Content-Type: application/json

["00000000-0000-0000-0000-000000000001"]
```

GET returns `{ "items": [...], "hasMore": false }`; POST is a **read-only** batch
lookup and returns an array of resolved choices/placeholders. A lookup returns only
requested IDs, even if the source returns unsolicited rows. It never changes values.
Encode setting names/keys as normal URL components.

To save, continue using the existing endpoint (no bulk-save API added):

```http
POST /api/settings/Pos:AllowedMethods
Content-Type: application/json

{"providerName":"G","providerKey":null,"settingValue":["cash","card"]}
```

UI guidance: Single => Select/Autocomplete; Multi => MultiSelect/checkbox group.
Use lazy search/paging for large catalogs and lookup for selected IDs missing from
loaded pages. Show disabled/stale selections visibly; do not silently drop them.
Keep reset separate from choosing `[]` or an allowed empty string. Cancel/discard
stale searches when the target changes. Definition `DefaultValue` and editor
`OverrideValue` remain separate: this does not add arbitrary-target effective values.

## Caching and invalidation

The framework intentionally does **not** cache dynamic catalogs across requests.
This avoids leaking catalogs across users, companies, tenants or cultures and makes
source changes visible on the next call. Static definitions remain catalog-cached;
localized option DTOs are produced per request.

A source can implement its own optional cache. Its key must include every relevant
dimension: source/setting, normalized target, tenant/user authorization boundary,
culture, query/page/lookup IDs. Invalidate when source rows, enabled state, scope
membership or access rights change; use a bounded TTL as a fallback, not the only
security invalidation mechanism. Avoid caching validation results beyond the
transaction/request without a reliable invalidation policy.

## Verification

`SettingOptionsTests`, `SettingOptionValidationTests` and
`SettingOptionsDatabaseTests` cover the typed/static/dynamic flows. The DB-source
integration test uses a real in-memory SQLite warehouse table, filters by the
explicit company target before paging, validates a warehouse outside the first
page, and observes disable/delete changes without a cross-request catalog cache.
This table exists only in the test; no production warehouse schema is introduced.
