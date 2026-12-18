# Organization management additions

`OrganizationService` and `IOrganizationService` now expose ten additional operations.
All original methods and HTTP routes remain available. The additions are virtual on
`OrganizationService`; interface defaults throw `NotSupportedException` so existing
custom implementations remain source-compatible but must implement the new operations
to support their endpoints.

## Methods and routes

Company routes are relative to `/api/organization/companies`.

| Service method | HTTP route | Permission (`organization:` prefix) |
| --- | --- | --- |
| `UpdateCompanyAsync(id, input)` | `PUT /{id}` | `companies:update` |
| `SetCompanyActiveAsync(id, isActive)` | `PUT /{id}/status` | `companies:setActive` |
| `RemoveGroupAsync(companyId)` | `DELETE /{companyId}/group` | `companies:assignGroup` |
| `GetBranchesAsync(companyId)` | `GET /{companyId}/branches` | `companies` |
| `GetBranchAsync(companyId, branchId)` | `GET /{companyId}/branches/{branchId}` | `companies` |
| `UpdateBranchAsync(companyId, branchId, input)` | `PUT /{companyId}/branches/{branchId}` | `companies:updateBranch` |
| `SetBranchActiveAsync(companyId, branchId, isActive)` | `PUT /{companyId}/branches/{branchId}/status` | `companies:setBranchActive` |

Group routes are relative to `/api/organization/companyGroups`.

| Service method | HTTP route | Permission (`organization:` prefix) |
| --- | --- | --- |
| `GetGroupAsync(id)` | `GET /{id}` | `companyGroups` |
| `UpdateGroupAsync(id, input)` | `PUT /{id}` | `companyGroups:update` |
| `SetGroupActiveAsync(id, isActive)` | `PUT /{id}/status` | `companyGroups:setActive` |

Update company/group bodies contain `code` and `displayName`. Branch updates also
require `type` (the existing `BranchType` serialization rules apply). Status bodies
are `{ "isActive": false }` or `{ "isActive": true }`; omitting the flag is invalid.
Omitting `type` from a branch update is also invalid rather than silently resetting
it to `Standard`.

```csharp
await organization.UpdateCompanyAsync(companyId, new("HQ", "Head Office"));
await organization.UpdateBranchAsync(companyId, branchId,
    new("WH-01", "Main Warehouse", BranchType.Warehouse));
await organization.SetCompanyActiveAsync(companyId, false);
await organization.RemoveGroupAsync(companyId);
```

## Behavior and safety

- Codes are trimmed and uppercased; display names are trimmed. Code/name lengths
  are 1–50 and 1–250 characters respectively. Invalid updates do not partially
  modify the entity.
- Company and group codes are unique within their respective catalogs. Branch
  codes are unique **within a company**, excluding the entity being updated.
- Branch operations require both company and branch IDs to match; updates cannot
  move a branch between companies. Missing targets return 404; duplicates and
  main-branch safety conflicts return 409.
- A main branch cannot be deactivated or have its type changed. First select an
  active replacement of the same type with the existing `SetMainBranchAsync`.
  Renaming a main branch is allowed.
- Deactivation changes only the entity's active flag. It does **not** delete
  memberships, role assignments, branches, or business data. Reactivation restores
  the flag. Existing company/branch access checks continue to honor active flags.
- Group deactivation does not deactivate member companies or revoke their access;
  groups remain organizational metadata, not an additional authorization gate.
- Removing a group clears only the company's group link and is idempotent. It does
  not delete the group or the company. There is intentionally no company-delete API.
- Management branch reads include inactive branches and are sorted by code.
- Authorization runs inside the service before repository access as well as on
  each controller action. Company/branch IDs are forwarded to the management
  authorizer. New permissions use the existing global `U` management provider;
  no automatic grants are added.
- Mutations use the existing transactional unit of work. Change handlers and
  permission revision invalidation run after successful completion: company-scoped
  for company/branch changes, global for group changes. No schema migration is needed.

## Regression tests

`tests/Ramsha.Tests/OrganizationManagementTests.cs` covers exact authorization targets,
updates/normalization, duplicates, company-scoped branches, main-branch replacement,
reversible status changes, idempotent group removal, missing targets, explicit JSON
fields, and completion-only revision invalidation. Existing
`BuiltInModulePermissionTests` additionally checks permission registration and
controller policies.

Run with a .NET 10 SDK:

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter 'FullyQualifiedName~OrganizationTests|FullyQualifiedName~BuiltInModulePermissionTests'
```
