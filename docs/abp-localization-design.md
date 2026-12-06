# Localization design reference: ABP

The reference reviewed is ABP `dev` at
[`3ada018c064247c3044c78f1246afc555f3c3111`](https://github.com/abpframework/abp/tree/3ada018c064247c3044c78f1246afc555f3c3111).
This is a design alignment, not an ABP-compatible HTTP client implementation or a
claim to reproduce the entire ABP product.

## Source and documented behavior reviewed

- [Application configuration service](https://github.com/abpframework/abp/blob/3ada018c064247c3044c78f1246afc555f3c3111/framework/src/Volo.Abp.AspNetCore.Mvc/Volo/Abp/AspNetCore/Mvc/ApplicationConfigurations/AbpApplicationConfigurationAppService.cs): a separate bootstrap service, optional localized values, scoped configuration contributors.
- [Application localization service](https://github.com/abpframework/abp/blob/3ada018c064247c3044c78f1246afc555f3c3111/framework/src/Volo.Abp.AspNetCore.Mvc/Volo/Abp/AspNetCore/Mvc/ApplicationConfigurations/AbpApplicationLocalizationAppService.cs): culture-specific bundles with own texts/base-resource metadata and `OnlyDynamics`, comparing full values with static contributors.
- [Localization request contract](https://github.com/abpframework/abp/blob/3ada018c064247c3044c78f1246afc555f3c3111/framework/src/Volo.Abp.AspNetCore.Mvc.Contracts/Volo/Abp/AspNetCore/Mvc/ApplicationConfigurations/ApplicationLocalizationRequestDto.cs): required culture name and dynamic-only selection.
- [Language Management documentation](https://github.com/abpframework/abp/blob/3ada018c064247c3044c78f1246afc555f3c3111/docs/en/modules/language-management.md): base/target culture comparison, key/value and empty-target filtering, runtime overrides and restore-to-default.

Language Management is documented as **Pro**. Its private commercial implementation
was not inspected/copied; Ramsha's management behavior is independently implemented
from the published documentation.

## Ramsha mapping

| Responsibility | Ramsha |
| --- | --- |
| Bootstrap document | `IApplicationConfigurationService`, `/api/app-config` |
| Culture-specific client bundle | `IApplicationLocalizationService`, `/api/app-localization` |
| Future bootstrap extensions | configuration `Contributors` and `ExtraProperties` |
| Static/dynamic distinction | `ILocalizationResourceStore.IsDynamic` |
| Independent fallback controls | `LocalizationResourceReadOptions` |
| Database language/text administration | Translations module |
| Base/target editor comparison | `/api/translations/editor` with `baseCulture` and `culture` |
| Restore an override | `DELETE /api/translations/entry` |

`ApplicationConfigurationController` owns settings; `ApplicationLocalizationController`
owns three endpoints: the own/base/dynamic bundle at `/api/app-localization`,
merged batches at `/api/app-localization/resources`, and single merged resources at
`/api/app-localization/resources/{culture}/{resourceName}`. Configuration has only
`GET /api/app-config`; legacy aliases are removed. No separate
`LocalizationController` is registered.

Client services, their controllers, and discovery of explicitly client-classified resources
belong to MVC, not Translations. They work with JSON-only resources. Translations
supplies database language/store behavior and administration. A consuming wrapper
still needs only its Translations dependency and DbContext replacement.

## Deliberate Ramsha contracts and limits

- Keep `/api/app-config` and its localization DTO. Client reads use only the four
  canonical routes above, without legacy aliases; management routes are unchanged.
  Do not pretend they use ABP's exact wire format.
- Existing `includeLocalizationResources=false` default and culture DTO are kept.
  Existing inline and raw reads remain **merged** for i18next consumers.
- The dedicated `/api/app-localization?cultureName=en&onlyDynamics=false` endpoint
  normally returns **own** texts plus `baseResources`; clients must resolve bases.
  `onlyDynamics=true` returns full-minus-static differences, not a complete resource
  set. Apply it over matching static resources. Reload a full bundle after restoring
  an override so an absent delta does not leave a stale browser value.
- Client configuration is public by default for login pages. Resource registration
  alone does not expose text: the owning module opts in via `ExposeToClient()`.
  Unclassified ancestors block child exposure, including transitive inheritance;
  base access policies cannot be bypassed through children. Only a client-safe base
  omitted from an explicit endpoint map may be flattened without publishing its name.
  Keep explicit access policies and protected management endpoints.
- A custom dynamic store opts in with `IsDynamic=true`; default interface behavior
  keeps existing static stores compatible. Existing custom loaders must implement
  selective reads to serve own/static/dynamic projections; they fail explicitly
  rather than silently pretending to filter them.
- The comparison editor uses the selected base culture's normal Ramsha fallback,
  and the target's exact culture/resource (no parent-culture or base-resource
  fallback). No new per-resource default-culture fallback rules are introduced.
- Preserve the original editor response when `baseCulture` is absent. Restore
  deletes only the selected DB override, never JSON or an ancestor's override.
- No ABP tenancy model, external-resource synchronization, client-language maps,
  frontend component library, or general feature/settings/permissions bootstrap
  is introduced as part of this change.
