# Identity role flags and management HTTP API

## Two independent flags

- `IsDefault`: the Identity user-creation service and Account registration flow add this
  role to **new users** through ordinary global `UserRole`. They call the renamed
  `AddToDefaultRoles(user)` helper. The helper is idempotent for already assigned roles;
  toggling the flag does not synchronize existing users or remove previous memberships.
  Direct repository/UserManager callers own their creation workflow and must invoke the
  helper if they want default-role assignment. A default role is not an organization
  membership and does not grant access to companies/branches.
- `IsSystem`: a system-owned role. Trusted bootstrap code creates/names the role and calls
  `MarkAsSystem()` before persistence. The flag has a private setter and is absent from
  create/update management DTOs; clients cannot mark/unmark system ownership. There is no
  public unmark API. The role entity rejects exact-name changes (including case-only
  changes), the manager rejects rename/delete, and the application update rejects rename
  before changing the tracked entity. Same-name updates can change `IsDefault`.

The flags may both be true or false independently. There is no `IsStatic`, inheritance,
superuser bypass, automatic membership propagation, or grant-lifecycle maintenance.
`IsSystem` does **not** freeze permission grants. Those remain separately authorized by
Permissions. Raw SQL/repository deletions and custom replacement managers/services are
trusted extension points and must preserve the invariant themselves.

The read role DTO contains `isDefault` and `isSystem`. The neutral `RoleInfo<TId>` and
permission role options carry both. Resolved permission targets expose `isDefaultRole`
and `isSystemRole` (null on non-role targets). These flags are metadata, not an allowance
to edit grants or a substitute for `canUpdate`.

Create accepts `name` and `isDefault`. Update accepts `name` and optional nullable
`isDefault`; omitting/null preserves the existing flag. `IsSystem` is not writable via
HTTP. Rejected system-role operations use `Identity:Roles:SystemRoleProtected`.

## Explicit HTTP authorization

Every built-in `/api/users` and `/api/roles` action declares its exact permission from
`IdentityPermissions` (Shared), defined/registered in `IdentityPermissionDefinitionProvider`
(Contracts). `identity:users` and `identity:roles` allow reads only. Create/update/delete,
user-role management, password changes/replacement, email/username changes and lockout
have independent child permissions. No implicit parent-to-child authorization exists.

The old `Ramsha.Identity.Management` host-policy placeholder was removed. Authentication
and explicit global U/R permission grants are required; a logged-in user or a scoped
organization grant alone does not authorize global Identity management. Hosts can still
supply explicit ASP.NET policies under the actual permission names if they deliberately
own the authorization decision. Use separate protected self-service Account endpoints
for normal users. Trusted direct Identity service calls still require caller-owned
authorization; HTTP attributes do not secure arbitrary direct service invocation.

Responses from both management controllers are `no-store`. All user actions now establish
a UoW, including reads/password changes/role removal that formerly relied on ambient HTTP
middleware. Hosts must still configure their normal request/UoW infrastructure.

## Routes and request bodies

Existing route paths and HTTP methods remain unchanged. GET `/api/roles` no longer accepts
or requires an unused id; the role-service/facade `GetList()` contract is parameterless.

| Route | Body / result |
| --- | --- |
| GET `/api/roles`, GET `/api/roles/{id}` | Role list/detail with both flags |
| POST `/api/roles` | `{ "name": "Reader", "isDefault": true }` |
| PUT `/api/roles/{id}` | `{ "name": "Reader", "isDefault": false }` |
| DELETE `/api/roles/{id}` | Rejects system roles before deletion/cleanup handlers |
| GET `/api/users`, GET `/api/users/{id}` | User list/detail, including `lockoutEnabled`, `lockoutEnd`, `accessFailedCount` |
| POST `/api/users`, PUT/DELETE `/api/users/{id}` | Existing create/update/delete contracts |
| GET `/api/users/{id}/roles` | Ordinary global role names, not scoped assignments |
| POST/DELETE `/api/users/{id}/roles/{roleName}` | Add/remove ordinary global role |
| PUT `/api/users/{id}/roles` | JSON array of ordinary global role names |
| POST `/api/users/{id}/password/change` | `{ "oldPassword": "...", "newPassword": "..." }` |
| POST `/api/users/{id}/password/set` | `{ "password": "..." }` |
| POST `/api/users/{id}/email/set` | `{ "email": "user@example.com" }` |
| POST `/api/users/{id}/username/set` | `{ "userName": "reader" }` |
| POST `/api/users/{id}/lockout` | `{ "end": "2026-12-31T00:00:00Z" }` or `{ "end": null }` |
| POST `/api/users/{id}/unlock` | No body; clears lockout end as before |

The five scalar mutation requests now bind from **JSON bodies only**, not query strings.
Missing required fields/invalid email are rejected by API model validation. Never put
passwords in URLs, access logs, analytics, or client error reporting. Administrative
password replacement validates under the current Identity policy before replacing the
existing hash (and updates the security stamp), rather than removing the old password
before finding out that the replacement is invalid. No token is returned by these routes.

The review matched all existing user/role service operations to routes; no duplicate
claim/token/session APIs were invented. Paging/search remain the existing APIs' contract,
not a new unbounded token or secret-export endpoint. Optional Organization scoped-role
assignment management remains owned by Organization, not duplicated under Identity.

## Upgrade without data loss

This is an intentional contract/model change with **no compatibility aliases**:

1. Replace `IsBase` / JSON `isBase` with `IsDefault` / `isDefault`; replace
   `AddToBaseRoles` with `AddToDefaultRoles`, and permission-target `isBaseRole` with
   `isDefaultRole`. Add the system-role read metadata to clients as needed.
2. In the application's own reviewed migration, **rename the existing IsBase column to
   IsDefault preserving every value**, and add non-null IsSystem defaulting to false.
   Do not drop/recreate the old column or infer system ownership from IsDefault.
   If physical schema migration is deferred, explicitly map the new CLR property to the
   deployed old column in the consumer model; no legacy CLR alias is provided.
3. Mark only known system roles via trusted bootstrap/data upgrade, after assigning their
   exact names. Do not automatically mark every default/existing role as system-owned.
4. Update custom role-service implementations/facades to parameterless `GetList()` and
   clients to JSON bodies for the five scalar mutation routes. Configure the management
   authorization policy before exposing the built-in controllers.

No framework or demo migration/snapshot was generated or rewritten. Applications own
schema updates; context separation, global R/RoleName keys, independent RC/RCB grants,
and explicit Organization cleanup transaction requirements remain unchanged.

### Review hardening: role assignment during creation

Supplying a nonempty `CreateRamshaIdentityUserDto.Roles` list requires both
`identity:users:create` and `identity:users:manageRoles`. The extra check runs before
creating a user or opening the action UoW, so bundled role assignment cannot bypass
its separate permission. Omitted/empty explicit Roles remains ordinary creation;
trusted server-configured default roles still apply without an extra client capability.
`IdentityUserCreatedDomainEvent<TUser>` is emitted after successful creation only,
not by ordinary updates or the cleanup update used during deletion.

## Live roles on existing credentials

Global Identity roles can now be refreshed after authentication without reissuing a
JWT/cookie. See [Dynamic claims and live roles](identity-dynamic-claims.md) for the
layered pipeline, custom-store requirements, configuration and non-HTTP usage.
RC/RCB organization roles remain separate from global role claims.
