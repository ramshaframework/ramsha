# Company baselines and branch overrides

Policy switches and administrative protections are documented in [permission-policy-settings.md](permission-policy-settings.md). Inheritance defaults to enabled, but can now be restricted by host limits and global settings. Management switches never ignore existing runtime states.

## Evaluation contract

- `UC → UCB`: the same user's company baseline, overridden in one exact branch.
- `RC → RCB`: the same role's company baseline, overridden in one exact branch.
- At branch scope, active/unexpired **company and branch role assignments** both participate. For each distinct role, apply its branch override to its company baseline.
- A branch assignment does not become a company assignment or give access to other branches. Existing organization access and user/company/branch liveness checks remain mandatory.
- No explicit branch row means **Inherit**. An allow row means **Allow**. A denial row means **Deny**.
- A local denial suppresses only its own chain. It is never returned as `PermissionStatus.Deny` to the central checker (which would veto every other source). Other roles, direct grants, or U/R can still allow the permission.
- Provider eligibility still applies: inherited grants must allow UC/RC, direct branch allows must allow UCB/RCB. Tree parents do not grant children.
- In a company-only request branch overrides are not evaluated; company role assignment and AllBranches requirements remain unchanged.

## Existing write API, additive contract

No endpoint or method was removed. Use `PUT /api/permissions` with the resolved branch target and the existing `permissions` array.

`PermissionInput` retains required `name` and `isEnabled`, and adds nullable `overrideState`:

| overrideState | isEnabled | Meaning |
|---|---|---|
| omitted/null | true | Legacy direct allow; replaces a local denial |
| omitted/null | false | Legacy removal of local state, returning to inheritance |
| 0 (Inherit) | false | Remove local state |
| 1 (Allow) | true | Explicit local allow |
| 2 (Deny) | false | Explicit local denial |

Explicit overrideState is valid only for RCB/UCB. Unknown values and inconsistent boolean/state combinations reject the batch. Unmentioned permissions are unchanged. Numeric enum values work with default JSON options; hosts enabling enum strings should use their configured serialization contract.

Example (providerKey must come from target resolution, not frontend concatenation):

```json
{
  "providerName": "UCB",
  "providerKey": "<resolved branch target key>",
  "permissions": [
    { "name": "invoices:create", "isEnabled": false, "overrideState": 2 },
    { "name": "invoices:approve", "isEnabled": true, "overrideState": 1 },
    { "name": "invoices:read", "isEnabled": false, "overrideState": 0 }
  ]
}
```

`AssignAsync`/POST still writes an allow. `RevokeAsync`/DELETE still removes the local row; **DELETE does not mean Deny**. Removing a denial may restore an inherited allow and is therefore authorized as an increase in access when applicable.

## Read API

- `PermissionInfo.IsAssigned` remains direct positive state, not effective access. A denial is false. Branch responses additionally include `overrideState` (0/1/2); non-branch responses use null.
- Editor items retain existing fields and add:
  - `overrideState`: local branch state, null for non-branch targets.
  - `isInheritedGranted`: eligible positive company baseline, before local override.
  - `isEffectiveGranted`: result for **this user/role chain**, not all sources of a target user's permissions.
- For actual caller access use `/api/permissions/effective` with explicit company/branch. All grant sources continue to be evaluated there.
- `isAllowed` describes positive-grant eligibility, not unconditional authority to mutate. Restoring inheritance may need additional authorization.

## Security and invalidation

- Removing a stored denial over a positive parent grant is checked as enabling: self-escalation prevention, active target access, and delegated grant ceilings apply, including legacy DELETE/false.
- RC updates account for the actor holding that role through a branch assignment. RCB updates account for the actor holding a company assignment.
- Branch role assignment checks include RC baseline and local RCB result. Company assignment checks include baseline plus existing overrides in accessible branches of the target.
- The existing transaction/callback path is retained. Post-commit callbacks clear scoped caches, bump user/company revisions and audit the new override state. Failed mutation audits include overrideState too.
- Default application and domain stores both support direct Allow/None/Deny. Custom IPermissionStore implementations storing denials must additionally implement `IPermissionStateStore`; positive-only legacy stores remain supported via fallback.
- As before, authorization reads followed by writes are not a serializable cross-request security transaction. Do not infer protection against every concurrent policy/assignment change from request-scoped caching or revision markers.

## Database deployment requirement

`Permission.IsDenied` is a new non-null boolean column, default false. Existing rows must be backfilled as false, preserving their positive-grant meaning. No migration was generated or applied by this change.

**Before deploying this library against an existing database**, create/review/apply a migration in the host that owns its Permissions DbContext. Do not deploy against the old schema and do not use EnsureCreated as an upgrade strategy. Existing migrations/snapshots were not rewritten.

New branch inheritance can expand permissions of existing branch assignments (they now consume RC). Existing company assignments also honor local RCB overrides. Review current RC/RCB grants and assignments before rollout. No automatic grant-copying/backfill is performed.

## Verification status

Regression coverage was added for chain evaluation, persistence transitions, legacy removal, invalid batches, editor metadata, effective snapshots, denial removal/self-escalation, and inherited delegation ceilings. Existing scoped-role expectations were updated for the intentional inheritance change.

The local environment has no .NET SDK. C# syntax parsing is not compilation; tests must run in a .NET 10 environment before treating this change as production-verified.
