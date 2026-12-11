# Permission management and the ordinary role provider

## Default runtime providers

AuthorizationModule now registers U and R. U uses the user's ID. R uses keys supplied by
`IRolePermissionKeyProvider`; the default `ClaimsRolePermissionKeyProvider` reads authenticated role
claim **values**, including the identity's configured RoleClaimType and RamshaClaimsTypes.Role.
With normal ASP.NET Identity these values are role **names**, not IDs. R grants are the union of grants
for those keys; no applicable grant returns None, not Deny. Duplicate/blank keys are ignored.

`IRolePermissionKeyProvider` is the global R membership source; do not replace it
with company/branch memberships. Optional Organization composition adds independent
RC and RCB resolvers over RoleCompanyAssignment and RoleBranchAssignment. See
[Scoped role access](scoped-role-access.md) for exact keys, authorization and migration.
There is exactly one resolver per provider. Authorization itself still has no dependency
on Identity, Organization, company tables or branch tables.
Hosts must refresh/revoke stale claims when membership changes if using the default claims source.

The ERP instructions, without consumer implementation code, are in
[erp-scoped-permissions.md](erp-scoped-permissions.md).

## Administration security (behavior change)

All PermissionsController actions require authentication. All PermissionsService entry points,
including catalog reads and non-HTTP calls, call `IPermissionManagementAuthorizer` before accessing
catalogs or grants. The default implementation requires the `Ramsha.Permissions.Manage` policy:
authenticated user with trusted claim `ramsha:permissions:manage=true`. An existing host-defined policy
is preserved. Hosts must explicitly provide administrative authorization; ordinary authenticated
users no longer have implicit access to permission administration. This does not affect public
application configuration endpoints or runtime permission checks.

Hosts can configure the policy with resource-aware requirements/handlers or replace/decorate
`IPermissionManagementAuthorizer`. The resource contains Operation, ProviderName, ProviderKey and
proposed Changes for write calls (including the single-permission routes). Use it to enforce target
ownership, company/branch boundaries and delegation limits. Do not merely grant the default admin
claim to all logged-in users. Never expose the trusted IPermissionManager directly to untrusted clients.
Manual construction of PermissionsService without an authorizer fails closed; the original constructor
is retained, but property injection/DI must supply the configured management authorization dependency.

## Editor APIs

- GET `/api/permissions/providers`: `{ name, permissionCount }` entries for registered providers.
  Counts reflect definition eligibility, not effective or direct assignments.
- GET `/api/permissions/editor?providerName=R&providerKey=Cashier`: direct grants for one target plus
  grouped, explicitly nested definitions in one response. Replace Cashier with a stable role ID when
  using a host role-key source based on IDs. The host must validate the target role/user exists and
  the administrator is allowed to manage it; the generic module validates only the provider and key shape.
- GET `/api/permissions/definitions`: existing compatible flat catalog shape.
- GET `/api/permissions?providerName=R&providerKey=Cashier`: existing direct-grant list (`isAssigned`).
- PUT `/api/permissions`: existing atomic changes-only batch (`name`, `isEnabled`), 1–1000 entries.
- Existing POST/DELETE single-grant routes remain, now using the same validation/atomic writer as PUT.

Editor response shape:
- Root: providerName, providerKey, groups.
- Group: name, displayName, description, permissions.
- Permission: name, displayName, description, isGranted, isAllowed, children.

Display names/descriptions resolve per request UI culture without modifying singleton definitions.
The tree comes from explicit Children relationships, not permission name punctuation. Each node's
grant is independent. Empty provider restrictions allow all registered providers. Disallowed nodes
remain visible for navigation and for removal of legacy direct grants; new grants are rejected, but
revocation remains allowed. The editor does not calculate effective user access or permission sources.
No explicit negative grants, provider-label registry, entity lookup UI, permission inheritance or
optimistic concurrency contract is introduced. The host owns target selectors, scope-aware authorization,
role assignments, audit/delegation rules and any effective-access inspection.

GetAllAsync now loads direct assignments with one exact provider/key repository query rather than
one query per definition. It does not decrypt/read setting values, and it never evaluates a target
user under the administrator's runtime context. PUT updates only named permissions; omitting a name
is not a revoke. Multiple PUT requests do not share a transaction. Existing single-write clients now
receive the same unknown-provider/definition and disallowed-provider validation as batch clients.

No new persistence tables, columns, migrations or packages. `providers` and `editor` are literal
controller routes (like the existing `definitions` route); avoid using these reserved route segments
as permission names for single-permission API operations.
