# Permission definitions and bulk assignment updates

## Definitions

`GET /api/permissions/definitions` returns each permission's group name and
provider names. An empty provider list in a definition means unrestricted:
the API expands it to the names of all configured permission value resolvers.
Explicit definition restrictions are returned unchanged. The cached definitions
are not mutated by response expansion. Children have their parent's group name;
provider restrictions are not implicitly inherited by children.

## Update multiple assignments

```http
PUT /api/permissions
Content-Type: application/json
Authorization: Bearer <access-token>

{
  "providerName": "U",
  "providerKey": "user-id",
  "permissions": [
    { "name": "products:manage:create", "isEnabled": true },
    { "name": "products:manage:update", "isEnabled": true },
    { "name": "products:manage:delete", "isEnabled": false }
  ]
}
```

`U` is the built-in user resolver name. For another provider, use the name from
its registered `IPermissionValueResolver.GetProviderName()`. The provider must
be configured in `RamshaPermissionOptions.ValueResolvers`. The framework does
not infer whether a provider key identifies an existing user/role; hosts may
validate target keys according to their provider's domain.

- `true` creates a direct assignment if none exists.
- `false` removes matching direct assignments, including legacy duplicate rows.
- Permissions omitted from the request, other provider names, and other provider
  keys are unchanged. Disabling a user assignment is not an explicit deny and
  does not remove access granted through a role or another resolver.
- Repeating a completed request sequentially is idempotent. This does not add a
  database uniqueness constraint or serialize competing concurrent requests.
- `isEnabled` is required: omission is a malformed request, not implicit `false`.
- Send 1–1000 items. Blank identifiers, null items and duplicate permission names
  are rejected. Names use the definition store's case-sensitive lookup semantics.
- All definitions must exist. Enabling a permission restricted to other providers
  is rejected. Revocation is allowed even if a definition now excludes this
  provider, so stale grants can be cleaned up.
- The entire batch is validated before any writes. The manager owns a new
  transactional unit of work (`requiresNew: true`), saves/completes once, and
  rolls back on failure. This deliberately commits independently of an outer
  caller's unit of work. Use a transactional database provider; nontransactional
  custom repositories cannot provide rollback guarantees.

Success returns HTTP 200 using the existing Ramsha success-result format.
Unknown definitions return 404, unsupported enable operations return 403, and
invalid inputs return a 4xx validation result. Invalid JSON/model validation
returns 400 before reaching the service.

### Authorization is essential

The new action has `[Authorize]`, requiring the host's default authorization
policy. **Authentication alone is not administrator authorization.** The host
must restrict permission-management routes to trusted administrators, for
example with its default policy, MVC authorization conventions, or a controller
policy. Do not expose this endpoint to ordinary authenticated users. Apply the
same protection to the existing single-assignment POST/DELETE routes as well.
The library does not assume an application-specific administrator role name.

## Tests

`tests/Ramsha.Tests` includes domain tests for mixed batches, provider/key
isolation, validation, idempotence and cancellation; HTTP tests for binding,
malformed payloads and authentication; and real in-memory SQLite commit/rollback
tests using the bulk manager and unit-of-work implementation. Repository adapters
are test doubles wired to EF Core/SQLite in the latter tests; these are not a
full end-to-end test of Ramsha's EF repository/provider registration.
