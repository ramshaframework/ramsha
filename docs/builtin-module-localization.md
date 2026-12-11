# Built-in module resources and ERP extensions

The built-in **Shared** assemblies own two resources each, following the resource
composition pattern in the supplied ERP code export. Resource inheritance means
`ResourceDefinition.Extend<T>()`; CLR inheritance alone does not register a parent.
The public marker classes are not sealed, but no C# inheritance is required.

| Owning Shared module | Server resource / name | UI resource / name |
| --- | --- | --- |
| IdentitySharedModule | RamshaIdentityResource / RamshaIdentity | RamshaIdentityUiResource / RamshaIdentityUi |
| TranslationsSharedModule | RamshaTranslationsResource / RamshaTranslations | RamshaTranslationsUiResource / RamshaTranslationsUi |
| OrganizationSharedModule | RamshaOrganizationResource / RamshaOrganization | RamshaOrganizationUiResource / RamshaOrganizationUi |
| PermissionsSharedModule | RamshaPermissionsResource / RamshaPermissions | RamshaPermissionsUiResource / RamshaPermissionsUi |
| SettingsManagementSharedModule | RamshaSettingsManagementResource / RamshaSettingsManagement | RamshaSettingsManagementUiResource / RamshaSettingsManagementUi |

Namespaces are the corresponding `Ramsha.<Module>.Shared`. Resource names include
`Ramsha` deliberately: consumer `Identity` / `IdentityUi` or `AppIdentity` /
`AppIdentityUi` resources must not collide with framework definitions.

## Classification and ownership

- Each server resource `.Extend<RamshaResource>()` and is **not** client-exposed.
- Each UI resource has **no parents** and explicitly calls `.ExposeToClient()`.
  It never inherits its server resource, `RamshaResource`, or an application-wide
  backend resource. This prevents server-only text from entering the UI hierarchy.
- Each owner embeds `Resources/<Module>/{ar,en}.json` and
  `Resources/<Module>Ui/{ar,en}.json`. Both languages have matching keys and
  interpolation placeholders. Identity retains its policy-definition labels in
  the private server resource; Organization permission labels and Permissions
  workspace labels use their UI resources.
- Module server catalogs supply module message templates; UI catalogs supply reusable
  administration labels, prompts and permission-source descriptions. They contain no
  credentials, user data, grants, policy values or tenant-specific configuration.
- Registration is in Shared, not Contracts or Application. Activating Shared alone does
  not activate a database, full API, Identity, or middleware. In particular Translations
  resources do **not** require Translations persistence. Shared modules depend explicitly on LocalizationModule. Contracts depend on their own
  Shared module; integration still has no Application dependency.
- The module does not change the host's global `RamshaErrorLocalizationOptions.ResourceType`.
  Built-in error-producing services attach their owning server resource and message key
  as metadata; the response boundary translates only blank messages. The configured host
  error resource is searched first, then the owning module resource. Existing explicit
  messages remain unchanged. Machine-readable Code and HTTP status are not replaced by
  the localization key.

The ERP PDF contains application-specific dashboard/HR/department vocabulary and older
permission behavior. Those are not copied into framework resources. Framework R/RC/RCB
semantics, IsDefault/IsSystem and module boundaries remain as currently documented.

## Consumer example: AppIdentity resources

Place markers, JSON and registrations in the owning ERP Shared assembly/module, following
the same layer ownership. Definition providers and API contracts can reference that Shared
assembly; they do not own resource registration. No parallel localization system is needed. Explicit names are important
also when consumer marker classes use CLR inheritance.

```csharp
using Ramsha.Localization.Abstractions;

[ResourceName("AppIdentity")]
public class AppIdentityResource;

[ResourceName("AppIdentityUi")]
public class AppIdentityUiResource;
```

In the owning `AppIdentitySharedModule`, activated transitively by `AppIdentityModule`,
depend on `IdentitySharedModule` and register:

```csharp
context.Services.Configure<RamshaLocalizationOptions>(options =>
{
    options.Resources.Add<AppIdentityResource>()
        .Extend<RamshaIdentityResource>()
        .SetEmbeddedJson<AppIdentityResource>("Identity.Shared.Resources.Identity");

    options.Resources.Add<AppIdentityUiResource>()
        .Extend<RamshaIdentityUiResource>()
        .ExposeToClient()
        .SetEmbeddedJson<AppIdentityUiResource>("Identity.Shared.Resources.IdentityUi");
});
```

Use the **actual assembly manifest prefixes** from the ERP csproj; the example assumes
`Identity.Shared`. EmbeddedResource LogicalName must match each SetEmbeddedJson prefix.
The consumer can override framework keys in its own ar/en JSON and add ERP-only keys.
Child values override parent values, without modifying the built-in resource. Inheritance
and regional-language fallback work regardless of whether consumer options are configured
before or after the built-in module.

Repeat the same two independent chains for the other modules:

```text
Ramsha -> RamshaIdentity -> AppIdentity
          RamshaIdentityUi -> AppIdentityUi       (client)
Ramsha -> RamshaTranslations -> AppTranslations
          RamshaTranslationsUi -> AppTranslationsUi
Ramsha -> RamshaOrganization -> AppOrganization
          RamshaOrganizationUi -> AppOrganizationUi
Ramsha -> RamshaPermissions -> AppPermissions
          RamshaPermissionsUi -> AppPermissionsUi
Ramsha -> RamshaSettingsManagement -> AppSettings
          RamshaSettingsManagementUi -> AppSettingsUi
```

Expose the **consumer UI** at its owner too: client classification is not automatically
inherited. Do not expose the consumer server resource just to obtain UI labels. Consumers
can keep existing resource names instead of the App-prefixed example if they are distinct
from the built-in names.

Use `LocalizableString.Create<AppIdentityUiResource>(key)` for application-owned permission
labels and `IStringLocalizer<AppIdentityResource>` for application server text. Definitions
owned by the framework continue to reference their framework resource; a child resource
is not a global replacement for its parent. Overriding framework-owned definition labels
requires the application's explicit definition customization, not implicit resource mutation.

## Client delivery and translation editing

The existing `/api/localization` and `/api/configuration` mechanisms discover client-safe
resources when enabled. No new route is added. An empty endpoint allowlist discovers the
built-in UI resources; a host with an explicit allowlist must add its intended UI resources.
A UI child can only be delivered when all ancestors are client-safe. Server resources are
still available to authorized translation management, but not public client delivery.
`{{name}}` / `{{count}}` placeholders remain intact for the frontend; server templates use
composite-format placeholders as appropriate. Adding catalogs does not expose setting
values or permission data.

Database translation editing can override built-in or consumer texts through the existing
Translations store when the application explicitly selects it. Do not make static read
endpoints depend on that module or silently enable a database store just to load JSON.

## Rename notes for existing consumers

The replaced built-in marker/resource names are intentionally not retained as aliases:

| Former built-in marker / name | Replacement |
| --- | --- |
| IdentitySettingsResource / IdentitySettings | RamshaIdentityResource / RamshaIdentity |
| OrganizationResource / Organization (permission labels) | RamshaOrganizationUiResource / RamshaOrganizationUi |
| PermissionWorkspaceResource / PermissionsUi | RamshaPermissionsUiResource / RamshaPermissionsUi |

Update typed references and frontend resource names/endpoint allowlists accordingly.
ERP resources with former short names remain independent, not framework aliases. If the
application already stores translation overrides under the former built-in resource names,
review an application-owned data update preserving the keys/cultures/values and resolving
name collisions; do not automatically rename ERP-owned rows. No schema changes, migration
generation/application, ERP repository edits or compatibility fallback are included.

## Shared ownership correction

All ten resource marker types now live in `Ramsha.<Module>.Shared`, with their JSON
and registrations in `<Module>SharedModule`. There are no forwarding types or resource
registrations left in Contracts. `Ramsha.Organization.Shared` is the only newly created
Shared project; the other four already existed. Update consumer `using` directives from
`Ramsha.<Module>.Contracts` to `Ramsha.<Module>.Shared` for resource types. The manifest
prefix changes to `Ramsha.<Module>.Shared.Resources.…`; the logical resource names and
JSON keys remain unchanged by this layer correction, so no translation data rename or
migration is needed for this move. Contracts activation continues to work transitively.

## Actual domain/application error localization

Domain managers, application services, authorization checks and entity business invariants
in the five modules use `WithLocalizedMessage<Ramsha…Resource>(…MessageKeys.…, args)`.
Results retain a blank Message and culture-independent arguments until MVC/the global
exception handler writes the response. Organization middleware and the Settings exception
filter use the same `LocalizeForResponse` boundary. No translation-store reads are added
inside domain transactions.

```csharp
return RamshaResults.Invalid("Orders:Duplicate")
    .WithLocalizedMessage<AppOrdersResource>("Orders:DuplicateMessage", orderNumber);
```

`LocalizationKey`, `LocalizationResourceType` and `LocalizationArguments` are server-only,
JSON-ignored metadata. They survive generic result/error and exception conversions. A
consumer can override a message through its configured host resource; otherwise the owning
module supplies its English/Arabic template. Plain Code-only errors retain the existing
localization behavior. Technical configuration failures and log messages remain diagnostics,
not translated business messages. Entity business-invariant failures use `RamshaErrorException`
with Invalid/Forbidden status rather than surfacing raw ArgumentException/InvalidOperationException
as a server error.

Identity installs `RamshaIdentityErrorDescriber` in place of ASP.NET's default only (an
explicit consumer describer is preserved). Native validation codes such as
`PasswordTooShort` remain unchanged; field errors carry the owning resource, template key
and arguments until rendering. Store failures no longer expose raw database exception
messages. Consumer-provided explicit Identity descriptions remain explicit.

Request annotations use the reusable `LocalizedRequired<TResource>`,
`LocalizedEmailAddress<TResource>`, `LocalizedStringLength<TResource>`,
`LocalizedMinLength<TResource>` and `LocalizedMaxLength<TResource>` attributes. They retain
the built-in validation rules and field names and use the module server resource through
request services. Framework settings parse/option validation uses `Settings:*` keys in
`RamshaResource`; it does not depend on SettingsManagement. Invalid JSON is not embedded
in errors, and encrypted option values remain redacted.

## Permission definition ownership

`PermissionManagementDefinitionProvider` and its registration belong to
`Ramsha.Permissions.Contracts`. `PermissionManagementPermissions` (including GroupName)
belongs to `Ramsha.Permissions.Shared`. `PermissionManagementOptions` retains the configurable
root and derives child names from it; defaults come from the Shared constants. Contracts-only
activation registers definitions once without activating Permissions.Application or persistence.
Organization follows the same split: `OrganizationPermissionDefinitionProvider` in Contracts,
`OrganizationPermissions` constants in Shared. Resources and catalogs always remain in Shared.

## Built-in operation permission definitions

All five Contracts modules register their own permission definition provider without
activating their Application/API/persistence modules. Shared owns each permission-name
class and English/Arabic UI labels. Identity, Translations and Settings administration
permissions explicitly accept global U/R grants, preventing scoped grants from authorizing
global administration. Organization retains its U-only management definitions; the optional
Permissions.Organization integration owns resource-aware role assignment authorization.

See [built-in module permissions](builtin-module-permissions.md) for operation names,
endpoint gates, self-service exceptions and migration from removed claim policies.
