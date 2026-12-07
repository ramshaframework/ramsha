# ERP permission resolvers: U, R, UC, UCB

This is a **consumer example**, not new default framework behavior. Copy
[`examples/erp-permissions/ScopedPermissionResolvers.cs`](examples/erp-permissions/ScopedPermissionResolvers.cs)
into your ERP. Ramsha does not know your CurrentCompany/CurrentBranch or add an ERP table/migration.
The example is linked into regression tests so its Ramsha API usage is compiled and exercised.

## Providers

| Provider | Assignment key | Meaning |
| --- | --- | --- |
| U | UserId | Existing global direct user grant; opt-in in this example |
| R | RoleId | Permission of a role assigned to the user in the validated current scope |
| UC | ErpPermissionKeys.UserCompany(userId, companyId) | Direct user grant in a company and all its branches |
| UCB | ErpPermissionKeys.UserBranch(userId, companyId, branchId) | Direct user grant in one branch of one company |

No RC/RCB providers are necessary just to scope user-role membership. Role permissions are granted
once with R + RoleId; the ERP determines which roles the user currently holds. Use stable role IDs,
not translated names. Keep the exact same role-ID string format during assignment and lookup.

## 1. Implement the ERP adapters

Implement `IErpPermissionScopeReader` using your existing CurrentCompany/CurrentBranch and company/branch
membership rules. Validate the authenticated user, company membership, branch ownership and branch
access. A missing company is NOT a wildcard; return null. BranchId=null means a specifically authorized
company-wide/all-branches context. Return null for a forbidden scope. Do not fabricate an accessible
scope from a header. Memoize only within the request if needed, and never across scope switches.

Implement `IErpScopedRoleReader` against ERP user-role assignments:

```text
UserId | RoleId | CompanyId | BranchId (nullable)
```

Do not use unscoped Identity role membership as a substitute. The relevant query is:

```csharp
// Inside your ERP adapter; db/ScopedUserRoles are your own entities, not framework APIs.
var query = db.ScopedUserRoles.Where(x =>
    x.UserId == userId && x.CompanyId == scope.CompanyId);

query = scope.BranchId is Guid branchId
    ? query.Where(x => x.BranchId == null || x.BranchId == branchId)
    : query.Where(x => x.BranchId == null);

return await query.Select(x => x.RoleId).Distinct().ToListAsync();
```

Adapt ID types to your model (the example interfaces use string user/role IDs and Guid company/branch
IDs). Reject invalid, disabled, expired or foreign-company role assignments in this adapter too.
A company-wide assignment applies to all branches; an assignment to one branch never authorizes an
all-branches operation. Protect assignment writes with administrator/delegation policy, validate role
ownership, and prevent users from assigning privileges beyond their authority. Add appropriate ERP
uniqueness constraints, including the null-branch case, rather than generating framework migrations.

## 2. Register in your ERP module

After the Authorization/Permissions dependencies are registered, call in `BuildServices`:

```csharp
// Your implementations of the two example contracts:
context.Services.AddErpPermissionResolvers<ErpPermissionScopeReader, ErpScopedRoleReader>(
    enableGlobalUserGrants: false);
```

The two implementation names above belong to your ERP and must be implemented; they are not shipped
Ramsha types. The extension explicitly registers all resolver concrete types for DI, plus the two
scoped adapter services. `PostConfigure` replaces the options list with R, UC, UCB, or U, R, UC, UCB
when `enableGlobalUserGrants: true` is passed. This deliberately takes ownership of the resolver list;
merge any other custom providers explicitly. Do not register a second R resolver based on general role
claims. Keep provider manager/checker and ERP scope readers request-scoped, as in Ramsha's registration.

**Why U is opt-in:** an existing U grant is global and can authorize the user in every accessible
company/branch. It is not automatically reinterpreted as a scoped grant. Review/migrate existing U
grants deliberately before enabling them. To register all four, explicitly use `true` above.

Validate request authentication and scope access **before permission checks**, including U-only
permissions, and enforce the same company/branch boundary in data queries and resource writes.
The scoped resolvers return Deny for an invalid scope, but provider allowlists can skip them, so that
is defense in depth, NOT a replacement for the host scope-access gate. Never rely only on this gate
inside the role resolver. Check the operation's actual target scope, not a different selected branch.

## 3. Grant permissions through the existing manager

The following are calls from an authorized ERP administration operation:

```csharp
// Role permission, reused by every scoped assignment to that role.
await permissionManager.AssignAsync("Sales.Invoice.Create", "R", cashierRoleId);

// Direct user extras.
await permissionManager.AssignAsync("Sales.Invoice.View", "UC",
    ErpPermissionKeys.UserCompany(userId, companyId));
await permissionManager.AssignAsync("Sales.Invoice.Cancel", "UCB",
    ErpPermissionKeys.UserBranch(userId, companyId, branchId));

// Only if explicitly allowing global direct user grants:
await permissionManager.AssignAsync("Sales.Invoice.Export", "U", userId);
```

`IPermissionManager` lives in Ramsha.Permissions.Domain. Check manager results/errors in real code.
Use the same helpers for revoke/get/update. Keep ProviderKey a stable opaque identifier in the UI;
do not construct ad-hoc alternate formats. If a role ID is Guid, serialize it consistently at both ends.

For batch management via Scalar, use PUT `/api/permissions` with the host's administrator credentials:

```json
{
  "providerName": "R",
  "providerKey": "the-stable-role-id",
  "permissions": [
    { "name": "Sales.Invoice.Create", "isEnabled": true }
  ]
}
```

UC/UCB use the exact key from the helper. Provider restrictions on permission definitions must include
the desired providers (e.g. `.WithProviders(["R", "UC", "UCB"])`); an empty providers list permits all
registered providers. Omitting U from a permission allowlist disables U for that permission. Registration
does not authorize scope access or administration: hosts must enforce those policies themselves.

## 4. Runtime outcomes

For a user assigned Cashier at A/branch1 and SalesManager at B/all branches:

| Current scope | Effective roles |
| --- | --- |
| A / branch1 | Cashier |
| A / branch2 | None from these assignments |
| A / all branches | None from these assignments |
| B / any branch | SalesManager |
| B / all branches | SalesManager |

Within a valid scope, effective permissions are the union of applicable R, UC, UCB and optionally U
grants. Missing grants return None, not Deny. Removing one grant does not revoke access supplied by
another provider/role. Explicit negative grants are NOT implemented by this example or the current
boolean assignment store.

Use the host's normal permission authorization policies. When calling the checker explicitly, use
`IsAssignedAsync(principal, permissionName)`; this example does not use the currently unimplemented
single-string checker overload. Selecting company-only does not make a single-branch role usable for
an all-branches report. A report over just the user's permitted branches is a separate filtered mode.
For cross-branch writes, validate every affected target and its scope.

No cross-request permission cache is introduced. If the ERP adds caching, keys must include user,
company, branch and permission as appropriate, and invalidation must cover role permissions, scoped
role membership and direct grants. Company-wide changes also affect child-branch decisions.
