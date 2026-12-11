# Built-in module permissions

## Ownership

Each module's **Contracts** registers one `…PermissionDefinitionProvider`. **Shared** owns
its permission-name constants and bilingual UI labels. Contracts-only activation supplies
definitions without enabling APIs, persistence, Identity or Organization middleware.

| Module | Provider in Contracts | Names in Shared |
| --- | --- | --- |
| Identity | IdentityPermissionDefinitionProvider | IdentityPermissions |
| Translations | TranslationsPermissionDefinitionProvider | TranslationsPermissions |
| Organization | OrganizationPermissionDefinitionProvider | OrganizationPermissions |
| Permissions | PermissionManagementDefinitionProvider | PermissionManagementPermissions |
| SettingsManagement | SettingsManagementPermissionDefinitionProvider | SettingsManagementPermissions |

Names are exact and case-sensitive. Hierarchy is for navigation, not inheritance: a read
or parent grant does not implicitly grant create/update/delete. No grants are seeded by
registering definitions. Administrative Identity/Translations/Settings permissions accept
global U/R providers only. Organization retains U-only definitions, including its existing
company/group/access/assignment operations.

## Endpoint operations

- **Identity users**: `identity:users` for get/list/user-role reads; children `:create`,
  `:update`, `:delete`, `:manageRoles`, `:changePassword`, `:setPassword`, `:setEmail`,
  `:setUserName`, `:manageLockout` for their corresponding actions. Unlock also uses
  `:manageLockout`. These are arbitrary-user administration, not Account self-service.
- **Identity roles**: `identity:roles` for reads; `:create`, `:update`, `:delete` for writes.
- **Translations**: `translations:texts` for resources/list/editor reads; `:update` for
  either save route; `:restore` for deletion of an override. Language reads use
  `translations:languages`; mutations use `:create`, `:delete`, `:activate`, `:deactivate`,
  `:setDefault` respectively. Public `/api/localization` stays public and independent.
- **Organization**: controllers declare the exact existing Company/CompanyGroup/Access/
  RoleAssignment permission used by their application service. Current-user company/branch
  discovery requires authentication only, with membership filtering in the service.
- **Permissions**: management endpoints declare `PermissionManagementAuthorize` with
  ReadCatalog, ReadAssignments or UpdateAssignments. This uses the same **single**
  `PermissionManagementAuthorizer` as non-HTTP service calls. It honors configured root
  names and the editor's explicit target. Single writes pass their proposed grant/revoke;
  batch writes pass all proposed changes. Target resolution/audit has a catalog-capability
  gate and additional target-aware service checks. Own effective-permission GET/POST needs
  authentication only, never management permission.
- **Settings**: authenticated endpoints delegate to the target-aware application authorizer:
  `settings` for reads/options/editor/catalog/discovery, `settings:update` for saves,
  `settings:reset` for delete/reset, including JSON null saves. This check is deliberately
  in `ISettingManagementAuthorizer` at every service boundary, **not an additional blanket
  controller policy**: own-U, nonsecret `.UserEditable()` self-service must keep working
  without administrative grants. Provider normalization and per-item checks remain before
  value reads/mutations. Custom target authorizers remain replaceable. Discovery filters
  denied providers and editor item permissions are checked independently.

The optional Permissions.Organization integration supplies coarse role-assignment endpoint
policies using capabilities across accessible scopes, not session headers. The Organization
service and assignment policies still enforce the exact company/branch/target/delegation
before any mutation. The coarse gate alone never grants write or organization access.
Without integration, the ordinary Organization permission policies apply.

## Removed duplicate paths and naming

The claim-based `PermissionManagementPolicies`, `TranslationsAuthorizationPolicies`,
`SettingsAuthorizationPolicies`, and `IdentityApiPolicies` placeholder were removed.
Use actual grants, or intentionally configure host authorization under the actual
permission names. Old management claims alone do not authorize module administration.

`PermissionManagementAuthorizer` is the sole concrete permission management authorizer.
`IPermissionManagementAccess` holds actor/capability/scope reads and
`IScopedRoleAssignmentAuthorizer` holds assignment writes, backed by that same instance.
`PermissionsController` owns permission grants, effective permissions and target endpoints.
`PermissionAuditLogsController` separately owns `GET /api/permissionAuditLogs`, retaining
the catalog-capability gate, target-aware audit query filtering and no-store behavior.
`PermissionManagementOptions` configures the permission hierarchy, not endpoint activation.
Controllers use constructor-injected application contracts without an Enabled flag or
service-locator/404 gate. Contracts-only/integration-only hosts still register no application
implementations; hosts exposing the API must compose Permissions.Application (normally through
AddPermissions) or supply their own implementations. No old-name aliases are retained.

The Development-only SimpleAppDemo authentication supplements the three Settings permission
requirements for its explicitly enabled demo admin persona. It does not register a framework
management claim and is never enabled outside the existing Development/demo safeguards.
Normal authentication continues through the real permission handler.

## With and without Organization

`IEffectivePermissionsService` and `IPermissionTargetResolverService` are registered by
Permissions.Application regardless of Organization. They consume neutral Common.Domain
contracts, not Organization implementation modules. Without Organization, its default
scope validator denies all requested company/branch scopes and enumerates no companies,
and the default scoped assignment reader returns no assignments. Global U/R target
resolution and current-user effective permissions still work with a host-supplied user/
role finder (such as Identity). Missing/locked users remain denied; removing Organization
must never make arbitrary authenticated identities trusted.

With Organization, its validator and assignment reader supply membership/ownership and
scoped roles. The optional Permissions.Organization integration adds UC/UCB/RC/RCB resolvers.
Explicit inaccessible or fabricated scopes are rejected, never silently downgraded to global.
No API or Application dependency on Organization is introduced and no flag is needed.

The audit controller uses the standard inherited route convention:
`GET /api/permissionAuditLogs`. There is no audit-specific Route attribute and no alias
for the former nested audit URL. Authorization, scoped filtering and no-store remain unchanged.
