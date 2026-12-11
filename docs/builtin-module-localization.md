# Built-in module resources and ERP extensions

The built-in **Contracts** assemblies own two resources each, following the resource
composition pattern in the supplied ERP code export. Resource inheritance means
`ResourceDefinition.Extend<T>()`; CLR inheritance alone does not register a parent.
The public marker classes are not sealed, but no C# inheritance is required.

| Owning Contracts module | Server resource / name | UI resource / name |
| --- | --- | --- |
| IdentityContractsModule | RamshaIdentityResource / RamshaIdentity | RamshaIdentityUiResource / RamshaIdentityUi |
| TranslationsContractsModule | RamshaTranslationsResource / RamshaTranslations | RamshaTranslationsUiResource / RamshaTranslationsUi |
| OrganizationContractsModule | RamshaOrganizationResource / RamshaOrganization | RamshaOrganizationUiResource / RamshaOrganizationUi |
| PermissionsContractsModule | RamshaPermissionsResource / RamshaPermissions | RamshaPermissionsUiResource / RamshaPermissionsUi |
| SettingsManagementContractsModule | RamshaSettingsManagementResource / RamshaSettingsManagement | RamshaSettingsManagementUiResource / RamshaSettingsManagementUi |

Namespaces are the corresponding `Ramsha.<Module>.Contracts`. Resource names include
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
- Registration is in Contracts, not Application. Referencing/activating Contracts does
  not activate a database, full API, Identity, or middleware. In particular Translations
  resources do **not** require Translations persistence. Contracts now depend explicitly
  on LocalizationModule where necessary; integration still has no Application dependency.
- The module does not change the host's global `RamshaErrorLocalizationOptions.ResourceType`.
  Applications can use a typed `IStringLocalizer<TheirResource>` or select an application
  error resource that extends the relevant module resources. Existing explicit error
  messages remain explicit: adding a catalog does not translate arbitrary English
  strings or rewrite every error-producing service. The existing Code-only/blank-Message
  localization rules are unchanged.

The ERP PDF contains application-specific dashboard/HR/department vocabulary and older
permission behavior. Those are not copied into framework resources. Framework R/RC/RCB
semantics, IsDefault/IsSystem and module boundaries remain as currently documented.

## Consumer example: AppIdentity resources

Place markers and JSON in the existing owning ERP assembly, normally Identity.Contracts.
No extra project or parallel localization system is needed. Explicit names are important
also when consumer marker classes use CLR inheritance.

```csharp
using Ramsha.Localization.Abstractions;

[ResourceName("AppIdentity")]
public class AppIdentityResource;

[ResourceName("AppIdentityUi")]
public class AppIdentityUiResource;
```

In `AppIdentityModule` (or its owning Contracts module, activated by it), depend on
`IdentityContractsModule` and register:

```csharp
context.Services.Configure<RamshaLocalizationOptions>(options =>
{
    options.Resources.Add<AppIdentityResource>()
        .Extend<RamshaIdentityResource>()
        .SetEmbeddedJson<AppIdentityResource>("Identity.Contracts.Resources.Identity");

    options.Resources.Add<AppIdentityUiResource>()
        .Extend<RamshaIdentityUiResource>()
        .ExposeToClient()
        .SetEmbeddedJson<AppIdentityUiResource>("Identity.Contracts.Resources.IdentityUi");
});
```

Use the **actual assembly manifest prefixes** from the ERP csproj; the example assumes
`Identity.Contracts`. EmbeddedResource LogicalName must match each SetEmbeddedJson prefix.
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
