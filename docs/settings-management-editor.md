# Settings management integration: discovery, editor and authorization

## New APIs (existing APIs unchanged)

All settings endpoints require authentication, no-store responses and application-layer authorization.

- GET `/api/settings/providers`: array of `{ "name": "G" }` / `{ "name": "U" }` etc. Lists authorized
  **management** resolvers, not runtime C/M resolvers. Discovery has no target key and does not grant
  permission to manage arbitrary targets. The default administrator sees G/U, a regular signed-in user
  sees U. ERP providers appear only when registered and allowed by the host authorizer.
- GET `/api/settings/editor?providerName=G&groupName=Pos&includeChildren=true`:
  `groupName` is optional; without it all readable definitions are returned, including ungrouped ones.
  `includeChildren` defaults false and requires groupName when true. Unknown groups return 404.
  G accepts omitted/empty providerKey, U defaults to the current user ID. Other key formats belong to hosts.

Example editor response (illustrative definitions):

```json
{
  "providerName": "G",
  "providerKey": "",
  "groups": [
    {
      "name": "Pos",
      "displayName": "نقاط البيع",
      "description": "إعدادات نقاط البيع",
      "settingCount": 1,
      "parentName": null,
      "totalSettingCount": 1
    }
  ],
  "settings": [
    {
      "definition": {
        "name": "Pos:Copies",
        "groupName": "Pos",
        "valueType": "System.Int32",
        "defaultValue": 1,
        "description": "عدد نسخ الإيصال",
        "isSecret": false,
        "isVisibleToClients": false,
        "isUserEditable": false,
        "providers": [],
        "displayName": "نسخ الإيصال"
      },
      "overrideValue": null,
      "hasOverride": false,
      "canEdit": true,
      "canReset": false
    }
  ]
}
```

`overrideValue` is the EXACT stored value for the target provider/key, never runtime fallback or the
current administrator's value. `hasOverride` distinguishes absence from zero/false/empty strings and
from a present null returned by a provider. Secret override/default values are always null, including
for administrators; presence can be true and no decryption is needed for management reads. No inherited
value/source is inferred. Definition Providers=[] means all providers, not none. All names are opaque.

Groups are a flat parentName graph with authorized ancestors retained; settings reference groupName,
which can be null. Editor counts reflect only returned definitions after group/authorization filters.
The existing groups endpoint still counts its full authorized catalog. Names/descriptions localize at
response time; definitions are never mutated. Treat valueType as metadata, not an instruction to load
arbitrary CLR types in a frontend. No UI schema/enum registry is added in this change.

Writing keeps existing contracts:

```http
POST /api/settings/Pos:Copies
Content-Type: application/json
```

```json
{ "providerName": "G", "providerKey": null, "settingValue": 3 }
```

Reset: DELETE `/api/settings/Pos:Copies?providerName=G`, or POST with settingValue=null/omitted.
A JSON null reset is authorized as Reset, not Write. There is no atomic bulk save; never present a
sequence of independent writes as one transaction. canEdit/canReset are UI hints and authorization is
rechecked for every write/reset. canReset is false when there is no override. Errors from this controller
retain its existing `{ "message": "..." }` format; authentication/model validation can differ by host.
Existing GET value/list APIs keep their previous fallback semantics; the new editor explicitly returns
only overrides. Client configuration eligibility and secret protection are unchanged.

## Replaceable authorization

`ISettingManagementAuthorizer` (Contracts) accepts `SettingManagementResource` and returns
`SettingManagementAccess(IsPrivileged)` or throws 401/403. The default `SettingManagementAuthorizer`
(Application) uses the existing `Ramsha.Settings.Manage` policy. That policy now receives a resource,
not null; hosts with resource-specific handlers must support it.

Operations: DiscoverProvider, Read, Write, Reset. Scope checks have SettingName=null and GroupName
when applicable; the key is normalized first. Discovery has ProviderKey=null (even for G) and must be
handled separately, without trying to parse a target key. Item checks carry setting name/group plus
IsSecret/IsUserEditable and the normalized target key. They occur before protected metadata/values
are returned or writes executed. Collections omit item-level 403 denials before querying their values;
other errors propagate. Discovery omits 403-denied providers. Authentication is still enforced in the
service even for a custom authorizer. Duplicate management provider names fail explicitly.

IsPrivileged from scope authorization permits consideration of non-user-editable/secret definitions;
item authorization must still succeed. False retains the existing self-service restrictions. This is
not a bypass for host ownership or delegation checks. Default nonadmins may manage only their own U,
user-editable, nonsecret definitions. Administrators still cannot read secret values.

Hosts replace/decorate this contract to validate Company/Branch targets and setting-specific rights,
including read-only administration, while retaining intended self-service rules. Return privileged
access for a delegated scope only when appropriate, then throw 403 for individual operations/definitions
outside the delegate's authority. Write/reset implementations must enforce the same checks regardless
of the frontend's flags. This contract is authorization, not business-value validation: custom validation
of proposed values belongs in the owning ERP/domain integration; the resource does not carry raw secrets.
Trusted ISettingManager remains a server API, not an untrusted client boundary.

No Company/Branch runtime or management resolver is shipped by this change. No new persistence table,
migration, bulk writer or runtime cache is introduced. See [erp-settings-management.md](erp-settings-management.md)
for the no-code ERP agent handoff.

## Option / enum definitions

Definitions and editor items now include nullable `Options` metadata for Single /
Multi selection, Static / Dynamic source, localized option items, and lazy/inline
loading state. Existing ordinary settings return `Options = null`.

- `GET /api/settings/{settingName}/options` searches/pages an authorized catalog.
- `POST /api/settings/{settingName}/options/lookup` resolves selected JSON scalar
  IDs (read-only) and marks unknown/deleted choices stale.
- Both require the existing exact-target/item Read authorization and are no-store.
- Saves still use the existing per-setting endpoint; null means reset, and Multi
  `[]` means an explicit empty override. No bulk-save/effective-value API was added.

See [Option / enum settings](settings-options.md) for definitions, provider DI,
serialization, validation, paging, stale values and UI integration.

## Organization settings integration

See [Organization-scoped settings](organization-settings.md) for the optional
`Ramsha.Organization.Settings` bridge, target discovery, ERP replacement and the
`Ramsha.Organization.Permissions` package/namespace rename.
