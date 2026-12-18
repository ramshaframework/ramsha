# Organization-scoped settings

`Ramsha.Organization.Settings` is an **optional** bridge under `src/modules/organization`.
It moves reusable company/branch setting behavior out of ERP without making
`Ramsha.Settings` depend on Organization, Identity, HTTP or EF.

## Enable

Reference `Ramsha.Organization.Settings`, then compose the existing roots explicitly:

```csharp
using Ramsha.Organization;
using Ramsha.Organization.Settings;

services.AddRamsha(r => r
    .AddOrganization()
    .AddSettingsManagement()
    .AddOrganizationSettings());
```

Use the normal Organization and SettingsManagement persistence configuration. Keep
ERP's existing `AppSettingsDbContext`, schema, connection string, context replacement,
application setting definitions, secret protector and resource extensions. The bridge
creates no tables, DbContext, bootstrap data or migrations. It does not automatically
install Organization persistence, Identity or Organization.Permissions. Enable
`AddOrganizationPermissions()` separately when RC/RCB/UC/UCB permission evaluation is
wanted, and configure its normal Permissions dependencies as before.

The bridge module depends only on Organization contracts and SettingsManagement's
application layer. Runtime/manager resolvers and target authorization live in the bridge;
constants/key formatting live in `Organization.Shared`. The opt-in permission definition
extension and neutral target discovery contracts live in `SettingsManagement.Contracts`.
HTTP stays in `SettingsManagement.Api`; no bridge controller or ERP assembly is required.

## Providers and precedence

| Provider | Key | Runtime source |
|---|---|---|
| `Company` | company GUID in lowercase `D` format | trusted `ICurrentOrganization.CompanyId` |
| `Branch` | `company-guid:branch-guid`, both lowercase `D` | trusted company + branch |

`C` is still **Configuration**, not Company. Use
`OrganizationSettingProviderNames` / `OrganizationSettingProviderKeys` from
`Ramsha.Organization.Shared`; clients must reuse keys returned by the backend.

Default runtime order is **U → Branch → Company → G → C → M**. Management providers
are **U → Branch → Company → G**. Registration is idempotent and uses concrete type
anchors in `PostConfigure`, rather than matching class name fragments. Existing
explicit custom provider ordering is retained when a resolver is already present.

A definition's `Providers` list **filters** the registered order; it does not reorder it.
For organization business settings, explicitly allow `Branch`, `Company`, `G`, `C`, `M`
to prevent user U overrides from taking precedence. For personal preferences, retain
`U`, `G`, `C`, `M`. No UserCompany/UserBranch setting providers are added.

Without a branch, Branch reports absence and Company can win. Without a company,
both report absence. The organization context must already be trusted/validated by
the host's Organization middleware or server-side job. `Change` is not authorization.
False, zero and empty string are present values. Removing an override uses the existing
reset endpoint and reveals the next provider; it never deletes another scope's values.
Manager/editor reads remain exact-target reads, not inherited runtime values.

## Authorization

Every existing SettingsService entry point continues to authorize the selected target
and each item. The bridge decorates the registered `ISettingManagementAuthorizer`:

- A valid authenticated **Guid** local actor is required (matching Organization's user
  IDs). Conflicting authenticated identifiers and unauthenticated auxiliary IDs cannot
  select a different actor.
- Company management requires an active company and company-scope organization
  access (including selected-branches company membership, as in the ERP implementation).
  Access alone still cannot change Company settings without a company-level capability.
- Branch management requires active company/branch, correct parent company, and access
  to that branch. An inactive/wrong-company branch is rejected even for a global manager.
- Access membership is **not** a permission grant. In the actual target context, Read
  needs `settings`, Write needs `settings:update`, Reset needs `settings:reset`. Existing
  `U`/`R` providers are preserved and `RC`/`RCB`/`UC`/`UCB` are added by the opt-in
  Contracts definition extension. Ordinary ASP.NET operation policies remain enforced.
- The new **`settings:manageGlobal`** capability is global **U-only** (an exact user grant).
  With the framework default authorizer it grants global settings management
  and all setting operations on organization targets **the actor can access**. It does
  not create organization membership or bypass active scope checks. It is not seeded.
- G requires this exact global capability. Scoped permissions from active-company
  headers cannot authorize it. U is strictly personal: no other-user targets, including
  for global managers. Own-U access is always non-privileged and item access requires
  user-editable and non-secret metadata. Generic settings permissions cannot bypass
  these restrictions. An explicit host authorizer can narrow personal access but
  cannot upgrade it. Personal provider discovery is non-privileged.
- An explicit host authorizer registered **before the bridge** is retained and can
  reject target/item access even after the bridge's checks. Do not replace the decorated
  registration afterward unless the replacement performs equivalent security checks.

Scope changes are restored on success and exceptions. No shared membership cache is
introduced. Base secret redaction/encryption, item mutation guards, validation,
concurrency and after-commit notifications are unchanged. Direct domain managers and
runtime setting readers remain trusted server APIs, not an alternative HTTP boundary.

## Target discovery

The additive generic endpoint is owned by SettingsManagement, not Organization:

```http
GET /api/settings/targets?providerName=Company&search=acme
GET /api/settings/targets?providerName=Branch&parentProviderKey=<company-provider-key>
GET /api/settings/targets?providerName=Branch&operation=Write
```

`operation` is Read (default), Write or Reset. Branch `parentProviderKey` is optional:
omitting it lists manageable branches across accessible companies. This lets branch-only
managers find their targets without requiring permission to edit the Company target.
Returned objects have `providerKey`, `displayName`, `secondary`, `companyId`, `branchId`.
Search is case-insensitive over display name/code. Unauthorized/inactive targets are
omitted. The same target authorizer runs before returning each row. Cancellation is
propagated to organization queries. Without the optional integration the authenticated
endpoint returns an empty target list, not an Organization dependency/feature error.

The neutral `ISettingManagementTargetService` and provider contracts are directly
injectable outside HTTP. Provider discovery `/api/settings/providers` remains supported
and hides organization providers without a readable target. Editor item flags and
write/reset checks remain authoritative; discovery alone grants nothing.

## ERP replacement checklist

1. Replace the ERP Company/Branch runtime and manager resolvers, their option-list
   insertion and organization settings authorizer registration with the bridge module.
2. Replace `AppSettingProviderNames`/`AppSettingProviderKeys` references with the Shared
   helpers. Do not keep both resolver registrations (duplicate provider names fail).
3. Remove ERP's `SettingsTargetsController` after switching clients to the generic
   `/api/settings/targets` endpoint. Company selector keys become the Branch query's
   `parentProviderKey`; the frontend no longer composes branch keys.
4. Keep ERP's actual setting definitions/resources/DbContext. Map old AppSettings
   permission grants deliberately to the existing Read/Update/Reset names and the new
   global capability; no permission grants are copied or widened automatically.
5. **Check the omitted original `AppSettingProviderKeys` before rollout.** The supplied
   ERP excerpt did not include it. The new canonical format is documented above; if
   existing rows use a different format, align the codec/format or perform a separately
   reviewed data-preserving conversion first. This change neither guesses old separators
   nor silently rewrites existing stored values. No migration is generated/applied.

## Permissions bridge rename

`Ramsha.Permissions.Organization` has moved to:

- package/assembly/namespace: **`Ramsha.Organization.Permissions`**
- folder: `src/modules/organization/Ramsha.Organization.Permissions`

Replace the package reference and `using` statements. `OrganizationPermissionsModule`,
`AddOrganizationPermissions()`, resolver behavior, permission names, storage and grant
keys are unchanged. There is no compatibility shim/package. The solution, tests, docs
and central `docs/integration/Ramsha.Local.targets` mapping use the new name, and the
latter also maps the new `Ramsha.Organization.Settings` package to its local source.

## Verification

`OrganizationSettingsTests` covers canonical keys, exact scope reads, false/zero/empty
values, inheritance/filtering, idempotent registration/ordering, explicit management keys,
actual-target authorization and scope restoration, operation separation, global vs
membership checks, inactive/wrong-parent targets, custom-authorizer composition,
branch-only discovery, neutral target-service/action behavior and permission metadata.

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter 'FullyQualifiedName~OrganizationSettings|FullyQualifiedName~ScopedRoleResolver|FullyQualifiedName~PermissionBranchOverride|FullyQualifiedName~ModuleBoundary'
```
